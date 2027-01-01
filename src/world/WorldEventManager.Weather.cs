using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Godot;
using Terraria3D.audio;

namespace Terraria3D.world;

/// <summary>
/// Vanilla weather atmosphere adapted to the 3D world:
/// - Main.UpdateWind/ResetWindCounter wind target drift & smoothing, rainy wind boost.
/// - GameContent.Events.Sandstorm timing, severity intentions and smoothing.
/// - Main.NewLightning/UpdateWeather thunder delay, flash decay and Thunder_0..5 sounds.
/// - Paint the original Dust.png 268 (sandstorm) / 76 (wind gusts) frames plus a
///   translucent dust tint and lightning bolt/flash on a CanvasLayer below the HUD.
/// All numeric constants follow the decompiled 1.4.6.2 source; the world has no
/// 2D desert tile count / background style, so Sandstorm visuals are global rather
/// than zone-limited (documented 3D mapping).
/// </summary>
public partial class WorldEventManager
{
    private const float WindMaxAbs = 0.8f;
    private const float WindSmoothingBasePerTick = 0.0003f;
    private const float WindSmoothingDiffPerTick = 0.0015f;
    private const int WindMinLifeForFullWind = 120;
    // Main._minWind / _maxWind / _minRain / _maxRain (0.34 / 0.4 / 0.4 / 0.5).
    private const float WindyMinWind = 0.34f;
    private const float WindyMaxWind = 0.4f;
    private const float StormMinRain = 0.4f;
    private const float StormMaxRain = 0.5f;
    // Main.UpdateWindyDayState: time < 10800 || time > 43200 || !dayTime, where
    // Main.time is ticks since 4:30 AM (10800 ticks = 7:30 AM, 43200 = 4:30 PM).
    private const float WindyWindowStartMinutes = 450f;
    private const float WindyWindowEndMinutes = 990f;
    private const float SandstormDurationMinimumTicks = 28800f;
    private const float SandstormDurationMaximumTicks = 86400f;
    private const float SandstormSeverityStepPerTick = 0.003f;
    private const int CloudBgHourTicks = 3600;
    private const int CloudBgDayTicks = 86400;

    public float WindSpeedCurrent { get; private set; }
    public float WindSpeedTarget { get; private set; }
    public bool WindyEnoughForKiteDrops => Math.Abs(WindSpeedTarget) >= WindyMaxWind;

    // Vanilla Main.raining / rainTime / maxRaining / cloudAlpha.
    public double RainTime { get; private set; }
    public float MaxRaining { get; private set; }
    public float CloudAlpha { get; private set; }
    public bool IsItRaining => CloudAlpha > 0f;

    public bool SandstormHappening { get; private set; }
    public int SandstormTimeLeft => (int)Mathf.Ceil(_sandstormTimeLeftTicks);
    public float SandstormSeverity { get; private set; }
    public float SandstormIntendedSeverity { get; private set; }

    public float LightningFlash { get; private set; }
    public bool LightningBoltVisible { get; private set; }
    public int ThunderSoundCueCount { get; private set; }
    public Vector3 LastThunderCueWorldPosition { get; private set; }
    public int LightningTriggerCount { get; private set; }
    public int WeatherParticleCount => _weatherOverlay?.ActiveParticleCount ?? 0;
    public bool WeatherOverlayVisible => _weatherOverlay != null && _weatherOverlay.IsVisibleInTree();
    public bool BlizzardActive { get; private set; }
    /// <summary>Vanilla Main.IsItStorming = _shouldUseStormMusic (does not exclude Blizzard).</summary>
    public bool IsThunderstorm => _stormMusic;
    public bool IsWindyDay => _windyDayMusic;
    private bool HasSufficientSandstormWind() => Math.Abs(WindSpeedCurrent) >= 0.6f;

    // Vanilla Main.ladyBugRainBoost: ticks remaining of boosted natural rain chance.
    public int LadyBugRainBoost { get; private set; }
    private const int LadyBugRainTimeTicks = 1800; // NPC.ladyBugRainTime
    private const int MaxLadyBugRainBoostTicks = 18000; // 10 * ladyBugRainTime

    // Vanilla Main.coinRain and SceneState.UpdateShimmer (Main.shimmerAlpha).
    public int CoinRain { get; private set; }
    public int CoinRainDropsSpawned { get; private set; }
    public float CoinRainRollOverrideForTest { get; set; } = -1f;
    public int CoinRainLuckRollOverrideForTest { get; set; } = -1;
    public float ShimmerAlpha { get; private set; }
    public int RainSplashSpawnCount { get; private set; }
    public int RainSplashGfxRejectedCount { get; private set; }
    public int RainSplashRollOverrideForTest { get; set; } = -1;
    public int LastRainSplashDustType { get; private set; } = -1;
    public float LastRainSplashInitialScale { get; private set; }
    public float LastRainSplashInitialAlpha { get; private set; }
    public Vector2 LastRainSplashVelocityPx { get; private set; }
    public Vector2 LastRainSplashScreenPosition { get; private set; }
    public Vector3 LastRainSplashWorldPosition { get; private set; }
    /// <summary>0 none, 1 solid cell, 2 wet cell (latest Rain.Update hit).</summary>
    public int LastRainCollisionKindForTest { get; private set; }
    /// <summary>Vanilla Dust.dustWater(): water style -> splash DustID.</summary>
    public static int DustWaterTypeForStyle(int waterStyle) => waterStyle switch
    {
        2 => 98,
        3 => 99,
        4 => 100,
        5 => 101,
        6 => 102,
        7 => 103,
        8 => 104,
        9 => 105,
        10 => 123,
        12 => 288,
        _ => 33,
    };
    public int ActiveVisibleRainDropCount
    {
        get
        {
            int count = 0;
            for (int i = 0; i < RainDropPoolSize; i++)
                if (_rainDropVisible[i]) count++;
            return count;
        }
    }
    public int ActiveRainSplashCount
    {
        get
        {
            int count = 0;
            foreach (var splash in _rainSplashes)
                if (splash.Active) count++;
            return count;
        }
    }

    // Deterministic test hooks (negative = use vanilla RNG).
    public float RainNaturalStartRollForTest { get; set; } = -1f;
    public float RainChangeRollForTest { get; set; } = -1f;
    public int RainDurationOverrideForTest { get; set; } = -1;
    public float RainStrengthOverrideForTest { get; set; } = -1f;

    // Vanilla SceneState blizzard ambient loops.
    public bool BlizzardSoundActive => BlizzardStrongVolume > 0.0005f || BlizzardInsideVolume > 0.0005f;
    public float BlizzardStrongVolume { get; private set; }
    public float BlizzardInsideVolume { get; private set; }
    /// <summary>SceneState blizzard visual intensity: min(1, cloudAlpha*2) * outsideWeatherEffectIntensity.</summary>
    public float BlizzardOverlayStrength => _weatherOverlay?.BlizzardOverlayStrength ?? 0f;
    /// <summary>Vanilla BlizzardSky opacity (0..1, fades in/out at 1 per second while active).</summary>
    public float BlizzardSkyOpacity => _weatherOverlay?.BlizzardSkyOpacity ?? 0f;
    /// <summary>Vanilla SandstormSky opacity (0..1, fades in/out at 1 per second while active).</summary>
    public float SandstormSkyOpacity => _weatherOverlay?.SandstormSkyOpacity ?? 0f;
    /// <summary>Vanilla SceneState Sandstorm filter opacity min(1, severity*1.5).</summary>
    public float SandstormOverlayStrength => _weatherOverlay?.SandstormOverlayStrength ?? 0f;
    /// <summary>Vanilla Sandstorm.EmitDust active Dust 268 target (1100 * screenWidth/1920).</summary>
    public int SandstormDustTargetCount => _weatherOverlay?.SandstormDustTargetCount ?? 0;
    public bool StormNoiseFilterVisible => _weatherOverlay?.StormNoiseFilterVisible ?? false;
    public float StormNoiseFilterOpacity => _weatherOverlay?.StormNoiseFilterOpacity ?? 0f;
    public float StormNoiseOverlayOpacity => _weatherOverlay?.StormNoiseOverlayOpacity ?? 0f;
    public float StormNoiseFilterIntensity => _weatherOverlay?.StormNoiseFilterIntensity ?? 0f;
    public Vector2 StormNoiseFilterPosition => _weatherOverlay?.StormNoiseFilterPosition ?? Vector2.Zero;
    /// <summary>Exact ScreenShader.fx Filter*Foreground uniforms derived from vanilla shader data.</summary>
    public Vector2 StormNoiseFilterDirection => _weatherOverlay?.StormNoiseFilterDirection ?? Vector2.Zero;
    public Vector2 StormNoiseFilterImageSize => _weatherOverlay?.StormNoiseFilterImageSize ?? Vector2.Zero;
    public Vector2 StormNoiseFilterTargetPosition => _weatherOverlay?.StormNoiseFilterTargetPosition ?? Vector2.Zero;
    public Vector2 StormNoiseFilterScreenPosition => _weatherOverlay?.StormNoiseFilterScreenPosition ?? Vector2.Zero;
    public float StormNoiseFilterSwirlFrequency => _weatherOverlay?.StormNoiseFilterSwirlFrequency ?? 0f;
    public float StormNoiseFilterDirectionScale => _weatherOverlay?.StormNoiseFilterDirectionScale ?? 0f;
    public float StormNoiseFilterColorBoost => _weatherOverlay?.StormNoiseFilterColorBoost ?? 0f;
    public float StormNoiseFilterFeather => _weatherOverlay?.StormNoiseFilterFeather ?? 0f;
    public float StormNoiseFilterVignetteOffset => _weatherOverlay?.StormNoiseFilterVignetteOffset ?? 0f;
    /// <summary>Vanilla ScreenShaderData.Apply uScreenPosition = UnscaledScreenPosition -
    /// Main.offScreenRange under the shared 3D camera->vanilla pixel mapping.</summary>
    public Vector2 ResolveVanillaScreenPositionForShader(Vector2 viewport)
    {
        Vector2 raw = _weatherOverlay?.ResolveVanillaScreenPosition(viewport) ??
            new Vector2(-viewport.X * 0.5f, -viewport.Y * 0.5f);
        return raw - new Vector2(WeatherOverlay.VanillaOffScreenRange,
            WeatherOverlay.VanillaOffScreenRange);
    }
    /// <summary>Vanilla SceneState.outsideWeatherEffectIntensity (0 inside backwall .. 1 outside).</summary>
    public float OutsideWeatherEffectIntensity { get; private set; } = 1f;
    public bool PlayerBehindBackwall => _playerBehindBackwall;
    public float FluidCoverageViscosityMaskForTest(int fluidType) =>
        FluidSystem.CoverageViscosityMask((FluidType)fluidType);
    private AudioStreamPlayer? _blizzardStrong;
    private AudioStreamPlayer? _blizzardInside;
    private float _blizzardSoundVolume;
    private bool _weatherAudioEnabled;

    // Vanilla Main.cloudBGActive / cloudBGAlpha / numClouds overcast & cloud state.
    private float _cloudBgActiveTicks;
    public float CloudBackgroundAlpha { get; private set; }
    public float CloudBackgroundActiveTicks => _cloudBgActiveTicks;
    public bool CloudBackgroundActive => CloudBackgroundAlpha > 0f;
    public bool CloudBackgroundPeriodActive => _cloudBgActiveTicks > 0f;
    public int NumClouds { get; private set; }
    public int NumCloudsTemp => _numCloudsTemp;
    public int WeatherCounter => _weatherCounter;

    private bool _windyDayMusic;
    private bool _stormMusic;
    private float _windCounterTicks = 1800f;
    private float _extremeWindCounterTicks = 20f;
    private int _numCloudsTemp;
    private int _weatherCounter;
    private float _sandstormTimeLeftTicks;
    private float _lightningSpeed;
    private float _lightningDecay = 0.02f;
    private float _thunderDelayTicks;
    private float _thunderDistance;
    private bool _thunderSkipSound;
    private bool _blizzardForcedForTest;
    private bool _playerInSnowBiome;
    private bool _playerInDesertBiome;
    private bool _sandstormZoneForcedForTest;
    private float _snowBiomeScanTimer;
    private int _backgroundStyle;
    private float _backgroundDelay;
    private readonly Dictionary<int, int> _forestTreeBackgroundOverrideForTest = new();
    private bool _forestTreeBoundsOverrideForTest;
    private float _forestTreeBound0Override;
    private float _forestTreeBound1Override;
    private float _forestTreeBound2Override;
    private float _autoGfxQuality = 1f;
    private float _autoGfxRate = 0.01f;
    private float _autoGfxSecondAccumulator;
    private int _autoGfxFrameCount;

    /// <summary>Vanilla SceneMetrics.ZoneSandstorm = ZoneDesert && SurfaceAtmospherics && Sandstorm.Happening.</summary>
    public bool SandstormZoneVisible =>
        _sandstormZoneForcedForTest ||
        (SandstormHappening && _playerInDesertBiome &&
            (Cycle == null || Cycle.CurrentDepth == DepthLayer.Surface));
    /// <summary>Vanilla SceneMetrics.ZoneRain (ZoneSandstorm clears it).</summary>
    public bool ZoneRain =>
        IsRaining && SurfaceAtmospherics && !SandstormZoneVisible;

    public int BackgroundStyle => _backgroundStyle;
    public float BackgroundDelay => _backgroundDelay;
    public int PreferredBackgroundStyleForTest() => CalculatePreferredBackgroundStyle();
    public void SetBackgroundStyleForTest(int style, float delay = 0f)
    {
        _backgroundStyle = Mathf.Clamp(style, 0, 15);
        _backgroundDelay = delay;
    }
    public void AdvanceBackgroundStyleForTest(float seconds) =>
        UpdateBackgroundStyle(Mathf.Max(0f, seconds * 60f));
    public float ForestBackgroundHalfWidthForTest =>
        WorldPlan.IsBounded ? WorldPlan.BoundHalfX : WorldPlan.MacroHalfX * 3f;

    /// <summary>Vanilla WorldGen.GetCurrentBackgroundOfStyle forest treeBG group.
    /// WorldGen.RandomizeBackgrounds picks four distinct groups for styles 0/10/11/12.</summary>
    public int GetForestTreeBackgroundForStyle(int style)
    {
        if (_forestTreeBackgroundOverrideForTest.TryGetValue(style, out int ov)) return ov;
        int index = style switch { 0 => 0, 10 => 1, 11 => 2, 12 => 3, _ => -1 };
        if (index < 0) return -1;
        var groups = new int[4];
        for (int i = 0; i < groups.Length; i++)
        {
            int group = (int)(WorldPlan.HashSeed(WorldPlan.Seed, 0xF001u + (uint)i) % 9u);
            for (int probe = 0; probe < 4; probe++)
            {
                bool used = false;
                for (int j = 0; j < i; j++)
                    if (groups[j] == group) { used = true; break; }
                if (!used) break;
                group = (group + 1) % 9;
            }
            groups[i] = group;
        }
        return groups[index];
    }
    public void SetForestTreeBackgroundForTest(int style, int group) =>
        _forestTreeBackgroundOverrideForTest[style] = group;
    public void ClearForestTreeBackgroundOverridesForTest() =>
        _forestTreeBackgroundOverrideForTest.Clear();

    /// <summary>Vanilla WorldGen.RandomizeTreeStyle treeX boundaries 0..1, derived
    /// deterministically from world size/seed (Small 4200, Medium 6400, Large 8400).</summary>
    private Vector3 ComputeForestTreeBoundaries()
    {
        if (_forestTreeBoundsOverrideForTest)
            return new Vector3(_forestTreeBound0Override, _forestTreeBound1Override,
                _forestTreeBound2Override);
        float Unit(uint salt) => (WorldPlan.HashSeed(WorldPlan.Seed, salt) % 10000u) / 10000f;
        float u0 = Unit(0xF101u);
        return WorldPlan.WorldSize switch
        {
            "Small" => new Vector3(0.25f + 0.5f * u0, 1f, 1f),
            "Large" => new Vector3(
                0.10f + 0.3f * u0,
                0.35f + 0.3f * Unit(0xF102u),
                0.60f + 0.3f * Unit(0xF103u)),
            _ => new Vector3(
                0.134f + 0.4f * u0,
                0.467f + 0.4f * Unit(0xF102u),
                1f),
        };
    }
    public void SetForestTreeBoundariesForTest(float b0, float b1, float b2)
    {
        _forestTreeBoundsOverrideForTest = true;
        _forestTreeBound0Override = Mathf.Clamp(b0, 0f, 1f);
        _forestTreeBound1Override = Mathf.Clamp(b1, 0f, 1f);
        _forestTreeBound2Override = Mathf.Clamp(b2, 0f, 1f);
    }
    public void ClearForestTreeBoundariesForTest() => _forestTreeBoundsOverrideForTest = false;
    public float ForestTreeBoundaryNormalizedForTest(int index)
    {
        var b = ComputeForestTreeBoundaries();
        return index switch { 0 => b.X, 1 => b.Y, 2 => b.Z, _ => 1f };
    }

    public bool AuroraActive
    {
        get
        {
            bool zoneSnow = EffectiveSnowTileCount >= SnowTileThreshold;
            if (!zoneSnow || Cycle == null || !Cycle.IsNight) return false;
            bool blizzardWithEffects = GameSettings.StormEffects && BlizzardActive;
            if (blizzardWithEffects) return false;
            return (MainScene?.Graveyard?.VisualIntensity ?? 0f) < 0.5f;
        }
    }

    /// <summary>Vanilla Terraria maxTilesY for the selected world size
    /// (Small 4200x1200, Medium 6400x1800, Large 8400x2400; Infinite uses
    /// the Medium core height 1800).</summary>
    private static float VanillaMaxTilesY() => WeatherPlaneMapping.VanillaMaxTilesY();

    /// <summary>3D local voxel height of the bounded vertical world span mapped
    /// onto vanilla maxTilesY rows (top SkyCeilingY = row 0).</summary>
    private static float VerticalSpanVoxels() => WeatherPlaneMapping.VerticalSpanVoxels();

    public float VanillaMaxTilesYForTest => VanillaMaxTilesY();
    public float VerticalSpanVoxelsForTest => VerticalSpanVoxels();

    private static float HeatDistortionBottomThresholdLocalY()
    {
        float vanillaMaxTilesY = VanillaMaxTilesY();
        float span = VerticalSpanVoxels();
        return WorldPlan.MinWorldY + span * (320f / vanillaMaxTilesY);
    }
    public float HeatDistortionBottomThresholdLocalYForTest =>
        HeatDistortionBottomThresholdLocalY();
    private static float SunScorchHeatIntensity(float sunScorchCounter) =>
        Mathf.Clamp(sunScorchCounter / 300f, 0f, 1f) * 4f;
    public float SunScorchHeatIntensityForTest(float sunScorchCounter) =>
        SunScorchHeatIntensity(sunScorchCounter);

    /// <summary>Vanilla SceneState.ApplyVisuals HeatDistortion filter intensity num8.</summary>
    public float HeatDistortionIntensity
    {
        get
        {
            if (!GameSettings.HeatDistortion) return 0f;
            var main = MainScene;
            var terrain = main?.Terrain;
            var player = main?.Player;
            if (player == null || !GodotObject.IsInstanceValid(player)) return 0f;
            float intensity = 0f;
            if (player.SunScorchCounter > 0f)
            {
                // GetLerpValue(0, 300, sunScorchCounter, clamped: true) * 4.
                intensity = Mathf.Max(intensity,
                    SunScorchHeatIntensity(player.SunScorchCounter));
            }
            if (terrain == null) return intensity;
            Vector3 local = terrain.ToLocal(player.GlobalPosition);
            float threshold = HeatDistortionBottomThresholdLocalY();
            if (local.Y < threshold)
            {
                // flag2: (TileCenter.Y - (maxTilesY - 320)) / 120, min(1) * 2.
                float rows = WorldRowAtLocalY(local.Y) - (VanillaMaxTilesY() - 320f);
                float val2 = Mathf.Min(1f, rows / 120f) * 2f;
                intensity = Mathf.Max(intensity, val2);
            }
            else
            {
                // Vanilla flag3 uses Main.worldSurface (global row); map local Y
                // through the same vanilla maxTilesY row scale as rain/lightning.
                bool desertZone = _playerInDesertBiome ||
                    (Cycle?.ActiveVisualBiome ?? string.Empty) == "Desert";
                bool surfaceDesert = WorldRowAtLocalY(local.Y) < GlobalWorldSurfaceRow &&
                    desertZone && !ZoneRain && !SandstormZoneVisible;
                if (surfaceDesert)
                {
                    // Vanilla tileColor = ApplyColorOfTheSkiesToTiles(ColorOfTheSkies)
                    // then SkyManager.ProcessTileColor; default average simplifies to
                    // mean(ColorOfTheSkies). Intensity = outside*4*max(0,.5-cloudAlpha)*num9.
                    Color skies = Cycle?.ColorOfTheSkies ?? Colors.White;
                    float num9 = (skies.R + skies.G + skies.B) / 3f;
                    float outside = Mathf.Clamp(OutsideWeatherEffectIntensity, 0f, 1f);
                    float cloudAlpha = Mathf.Clamp(CloudAlpha, 0f, 1f);
                    float val3 = outside * 4f * Mathf.Max(0f, 0.5f - cloudAlpha) * num9;
                    intensity = Mathf.Max(intensity, val3);
                }
            }
            return intensity;
        }
    }

    /// <summary>Vanilla filter IsHidden = intensity &lt;= 0; UseHeatDistortion gates it.</summary>
    public bool HeatDistortionActive => HeatDistortionIntensity > 0f;

    public void SetAutoGfxQualityForTest(float quality, float rate = 0.01f)
    {
        _autoGfxQuality = Mathf.Clamp(quality, 0f, 1f);
        _autoGfxRate = rate;
        _autoGfxSecondAccumulator = 0f;
        _autoGfxFrameCount = 0;
    }
    public float AutoGfxQualityForTest => _autoGfxQuality;
    public float AutoGfxRateForTest => _autoGfxRate;
    public float GfxQualityForTest => GfxQuality;

    public void ApplyAutoGfxQualitySampleForTest(float fps) => ApplyAutoGfxQualitySample(fps);

    private void ApplyAutoGfxQualitySample(float fps)
    {
        if (fps >= 30f + 30f * _autoGfxQuality)
        {
            _autoGfxQuality += _autoGfxRate;
            _autoGfxRate += 0.005f;
        }
        else if (fps < 29f + 30f * _autoGfxQuality)
        {
            _autoGfxRate = 0.01f;
            _autoGfxQuality -= 0.1f;
        }
        _autoGfxQuality = Mathf.Clamp(_autoGfxQuality, 0f, 1f);
    }

    private void UpdateAutoGfxQuality(float dt)
    {
        if (GameSettings.GraphicsQuality != 0 || GfxQualityOverrideForTest >= 0f) return;
        if (dt <= 0f) return;
        _autoGfxSecondAccumulator += dt;
        _autoGfxFrameCount++;
        if (_autoGfxSecondAccumulator < 1f) return;
        float fps = _autoGfxFrameCount / _autoGfxSecondAccumulator;
        _autoGfxSecondAccumulator = 0f;
        _autoGfxFrameCount = 0;
        ApplyAutoGfxQualitySample(fps);
    }
    public bool ShowSandstormVisualsForTest => ShowSandstormVisuals;
    public bool ShowSandstormVisuals =>
        SandstormHappening && SandstormZoneVisible &&
        IsDesertVariantBackgroundStyle(_backgroundStyle) && _backgroundDelay < 50f;
    public static bool IsDesertVariantBackgroundStyle(int style) =>
        style is 2 or 5 or 13 or 14;
    public static bool IsForestBackgroundStyle(int style) =>
        style is 0 or 10 or 11 or 12;

    public void SetSandstormPaletteCountsForTest(int yellow, int purple, int crimson, int hallow)
    {
        _playerSandstormYellowTileCount = Mathf.Max(0, yellow);
        _playerSandstormPurpleTileCount = Mathf.Max(0, purple);
        _playerSandstormCrimsonTileCount = Mathf.Max(0, crimson);
        _playerSandstormHallowTileCount = Mathf.Max(0, hallow);
    }

    public float GfxQualityOverrideForTest { get; set; } = -1f;
    public float GfxQuality => GfxQualityOverrideForTest >= 0f
        ? Mathf.Clamp(GfxQualityOverrideForTest, 0f, 1f)
        : GameSettings.GraphicsQuality switch
        {
            1 => 1f,
            2 => 0.5f,
            3 => 0f,
            _ => Mathf.Clamp(_autoGfxQuality, 0f, 1f),
        };

    public int CalculatePreferredBackgroundStyle()
    {
        if (_sandstormZoneForcedForTest) return 2;
        var main = MainScene;
        if (main?.Terrain == null || main.Player == null ||
            !GodotObject.IsInstanceValid(main.Player))
            return 0;
        Vector3 local = main.Terrain.ToLocal(main.Player.GlobalPosition);
        string biome = Cycle?.ActiveVisualBiome ?? "Forest";
        // Vanilla Main.GetPreferredBGStyleForPlayer order: ZoneBeach, ZoneGlowshroom,
        // ZoneDesert, ZoneHallow, ZoneCorrupt, ZoneCrimson, ZoneJungle, ZoneSnow,
        // then forest WorldGen.treeX[] variants 0 / 10 / 11 / 12.
        bool beachZone = SceneZoneBeach ||
            ((biome is "Ocean" or "Beach") &&
                (Cycle == null || Cycle.CurrentDepth == DepthLayer.Surface));
        if (beachZone)
        {
            if (SceneZoneHallow || biome == "Hallow") return 6;
            if (SceneZoneCorrupt || biome == "Corruption")
                return EffectiveBloodTileCount <= EffectiveEvilTileCount ? 1 : 8;
            if (SceneZoneCrimson || biome == "Crimson") return 8;
            return EffectiveHoneyBlockCount <= 400 ? 4 : 3;
        }
        if (SceneZoneGlowshroom || biome is "GlowingMushroom" or "Mushroom" or "Glowshroom")
            return 9;
        bool desertZone = _playerInDesertBiome || biome == "Desert";
        if (desertZone)
        {
            if (SceneZoneCorrupt && EffectiveEvilTileCount > EffectiveBloodTileCount &&
                EffectiveEvilTileCount > EffectiveHolyTileCount) return 5;
            if (SceneZoneCrimson && EffectiveBloodTileCount > EffectiveHolyTileCount) return 14;
            if (!SceneZoneHallow) return 2;
            return 13;
        }
        if (SceneZoneHallow || biome == "Hallow") return 6;
        if (SceneZoneCorrupt || biome == "Corruption")
            return EffectiveBloodTileCount <= EffectiveEvilTileCount ? 1 : 8;
        if (SceneZoneCrimson || biome == "Crimson") return 8;
        if (SceneZoneJungle || biome == "Jungle") return 3;
        if (SceneZoneSnow || biome is "Snow" or "Tundra" or "Ice" || _playerInSnowBiome)
            return 7;
        float half = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : WorldPlan.MacroHalfX * 3f;
        float normalizedX = (local.X + half) / (2f * half);
        var treeBounds = ComputeForestTreeBoundaries();
        if (normalizedX < treeBounds.X) return 0;
        if (normalizedX < treeBounds.Y) return 10;
        if (normalizedX < treeBounds.Z) return 11;
        return 12;
    }

    private void UpdateBackgroundStyle(float ticks)
    {
        if (ticks <= 0f) return;
        int preferred = CalculatePreferredBackgroundStyle();
        if (_backgroundDelay < 0f)
        {
            _backgroundDelay += ticks;
            return;
        }
        if (preferred != _backgroundStyle)
        {
            bool oldForest = IsForestBackgroundStyle(_backgroundStyle);
            bool newForest = IsForestBackgroundStyle(preferred);
            if (oldForest && newForest &&
                GetForestTreeBackgroundForStyle(_backgroundStyle) ==
                GetForestTreeBackgroundForStyle(preferred))
            {
                // Vanilla DrawBG_HandleBackgroundTransition sets
                // instantBGTransitionCounter=1; the same DrawBG call then switches
                // bgStyle immediately (the counter only forces transition speed 1).
                _backgroundStyle = preferred;
                _backgroundDelay = 0f;
                return;
            }
            int limit = newForest ? 60 : 30;
            _backgroundDelay += ticks;
            if (_backgroundDelay > limit)
            {
                _backgroundDelay = -60f;
                _backgroundStyle = preferred;
                if (newForest) _backgroundDelay = 0f;
            }
            return;
        }
        if (_backgroundDelay > 0f)
            _backgroundDelay = Mathf.Max(0f, _backgroundDelay - ticks);
    }

    private CanvasLayer _weatherCanvas = null!;
    private WeatherOverlay _weatherOverlay = null!;
    private bool _weatherSaveDirty;
    public int WeatherSaveWriteCount { get; private set; }
    public int WeatherSaveLoadCount { get; private set; }
    private sealed class RainSplashParticle
    {
        public MeshInstance3D Node = null!;
        public Vector2 ScreenPosition;
        public Vector2 VelocityPx;
        public float Scale;
        public float Alpha;
        public bool Active;
    }
    private readonly List<RainSplashParticle> _rainSplashes = new();
    private QuadMesh? _rainSplashMesh;
    private Image? _rainSplashAtlas;
    private readonly Dictionary<int, StandardMaterial3D> _rainSplashMaterialCache = new();
    private int _rainSplashCursor;
    private float _rainSnowCoverage;
    private int _playerSnowTileCount;
    private int _playerDesertSandTileCount;
    private int _playerRawSandTileCount;
    private int _playerOceanSandTileCount;
    private int _playerSandstormYellowTileCount;
    private int _playerSandstormPurpleTileCount;
    private int _playerSandstormCrimsonTileCount;
    private int _playerSandstormHallowTileCount;
    private int _playerEvilTileCount;
    private int _playerBloodTileCount;
    private int _playerHolyTileCount;
    private int _playerHoneyBlockCount;
    private int _rawEvilTileCount;
    private int _rawBloodTileCount;
    private int _rawHolyTileCount;
    private int _rawHoneyTileCount;
    private int _playerJungleTileCount;
    private int _playerMushroomTileCount;
    private int _playerGraveyardTileCount;
    private int _playerSunflowerTileCount;
    private int _rawJungleTileCount;
    private int _rawMushroomTileCount;
    private int _rawGraveyardTileCount;
    private int _rawSunflowerTileCount;
    private int _playerShimmerTileCount;
    private int _playerDungeonTileCount;
    private int _rawDungeonTileCount;
    private float _sceneMetricsPlayerRow = float.NaN;
    private bool _sceneMetricsPlayerHasDungeonWall;
    private float _shimmerDarken;
    private float _shimmerBrightenDelayTicks;
    private int _activeMonolithType = -1;
    private bool _bloodMoonMonolith;
    private int _sceneShimmerMonolithState;
    private bool _crtMonolith;
    private bool _retroMonolith;
    private bool _noirMonolith;
    private bool _radioThingMonolith;
    private bool _echoMonolithActive;
    private int _partyMonolithCount;
    private bool _sceneMetricsPlayerInOceanDepth;
    private bool _playerBehindBackwall;
    private float _outsideWeatherEffectIntensityBackingValue = 1.1f;
    private static readonly Vector3I[] WallFaceNormals =
        [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];
    /// <summary>Vanilla Rain.NewRain snow coverage fraction (0..1) around the player.</summary>
    public float RainSnowCoverage => _rainSnowCoverage;
    public int PlayerSnowTileCount => _playerSnowTileCount;
    public int PlayerDesertSandTileCount => _playerDesertSandTileCount;
    public int PlayerRawSandTileCount => _playerRawSandTileCount;
    public int PlayerOceanSandTileCount => _playerOceanSandTileCount;
    public int PlayerJungleTileCount => _playerJungleTileCount;
    public int PlayerMushroomTileCount => _playerMushroomTileCount;
    public int PlayerGraveyardTileCount => _playerGraveyardTileCount;
    public int PlayerSunflowerTileCount => _playerSunflowerTileCount;
    public const int CorruptionTileThreshold = 300;
    public const int CrimsonTileThreshold = 300;
    public const int HallowTileThreshold = 125;
    public const int JungleTileThreshold = 140;
    public const int MushroomTileThreshold = 100;
    public const int GraveyardTileThreshold = 28;
    public int EvilTileCountOverrideForTest { get; set; } = -1;
    public int BloodTileCountOverrideForTest { get; set; } = -1;
    public int HolyTileCountOverrideForTest { get; set; } = -1;
    public int HoneyBlockCountOverrideForTest { get; set; } = -1;
    public int JungleTileCountOverrideForTest { get; set; } = -1;
    public int MushroomTileCountOverrideForTest { get; set; } = -1;
    public int GraveyardTileCountOverrideForTest { get; set; } = -1;
    public int SunflowerTileCountOverrideForTest { get; set; } = -1;
    public int EffectiveEvilTileCount => EvilTileCountOverrideForTest >= 0
        ? EvilTileCountOverrideForTest : _playerEvilTileCount;
    public int EffectiveBloodTileCount => BloodTileCountOverrideForTest >= 0
        ? BloodTileCountOverrideForTest : _playerBloodTileCount;
    public int EffectiveHolyTileCount => HolyTileCountOverrideForTest >= 0
        ? HolyTileCountOverrideForTest : _playerHolyTileCount;
    public int EffectiveHoneyBlockCount => HoneyBlockCountOverrideForTest >= 0
        ? HoneyBlockCountOverrideForTest : _playerHoneyBlockCount;
    public int EffectiveJungleTileCount => JungleTileCountOverrideForTest >= 0
        ? JungleTileCountOverrideForTest : _playerJungleTileCount;
    public int EffectiveMushroomTileCount => MushroomTileCountOverrideForTest >= 0
        ? MushroomTileCountOverrideForTest : _playerMushroomTileCount;
    public int EffectiveGraveyardTileCount => GraveyardTileCountOverrideForTest >= 0
        ? GraveyardTileCountOverrideForTest : _playerGraveyardTileCount;
    public int EffectiveSunflowerTileCount => SunflowerTileCountOverrideForTest >= 0
        ? SunflowerTileCountOverrideForTest : _playerSunflowerTileCount;
    public int PlayerShimmerTileCount => _playerShimmerTileCount;
    public int PlayerDungeonTileCount => _playerDungeonTileCount;
    public const int ShimmerTileThreshold = 300;
    public const int DungeonTileThreshold = 250;
    public int ShimmerTileCountOverrideForTest { get; set; } = -1;
    public int DungeonTileCountOverrideForTest { get; set; } = -1;
    public int EffectiveShimmerTileCount => ShimmerTileCountOverrideForTest >= 0
        ? ShimmerTileCountOverrideForTest : _playerShimmerTileCount;
    public int EffectiveDungeonTileCount => DungeonTileCountOverrideForTest >= 0
        ? DungeonTileCountOverrideForTest : _playerDungeonTileCount;
    /// <summary>Vanilla Main.worldSurface row (global max sampled surface row, without the +25 atmo margin).</summary>
    public float SceneMetricsWorldSurfaceRow => GlobalWorldSurfaceRow - 25f;
    public float SceneMetricsPlayerRow => _sceneMetricsPlayerRow;
    public bool UndergroundForShimmering =>
        !float.IsNaN(_sceneMetricsPlayerRow) &&
        _sceneMetricsPlayerRow > SceneMetricsWorldSurfaceRow + 84f &&
        _sceneMetricsPlayerRow < VanillaMaxTilesY() - 396f;
    public bool SceneZoneDungeon => EffectiveDungeonTileCount >= DungeonTileThreshold &&
        !float.IsNaN(_sceneMetricsPlayerRow) &&
        _sceneMetricsPlayerRow > SceneMetricsWorldSurfaceRow &&
        _sceneMetricsPlayerHasDungeonWall;
    public bool SceneZoneShimmer => EffectiveShimmerTileCount >= ShimmerTileThreshold &&
        UndergroundForShimmering && !SceneZoneDungeon;
    public int ShimmerMonolithStateOverrideForTest { get; set; } = -1;
    public int EffectiveShimmerMonolithState => ShimmerMonolithStateOverrideForTest >= 0
        ? ShimmerMonolithStateOverrideForTest : _sceneShimmerMonolithState;
    public int ActiveMonolithType => _activeMonolithType;
    public bool BloodMoonMonolithActive => _bloodMoonMonolith;
    public bool CRTMonolithActive => _crtMonolith;
    public bool RetroMonolithActive => _retroMonolith;
    public bool NoirMonolithActive => _noirMonolith;
    public bool RadioThingMonolithActive => _radioThingMonolith;
    public bool EchoMonolithActive => _echoMonolithActive;
    public int PartyMonolithCount => _partyMonolithCount;
    public float ShimmerDarken => _shimmerDarken;
    public float ShimmerBrightenDelayTicks => _shimmerBrightenDelayTicks;
    public bool SceneZoneCorrupt => EffectiveEvilTileCount >= CorruptionTileThreshold;
    public bool SceneZoneCrimson => EffectiveBloodTileCount >= CrimsonTileThreshold;
    public bool SceneZoneHallow => EffectiveHolyTileCount >= HallowTileThreshold;
    public bool SceneZoneSnow => EffectiveSnowTileCount >= SnowTileThreshold;
    public bool SceneZoneGlowshroom => EffectiveMushroomTileCount >= MushroomTileThreshold;
    public bool SceneZoneJungle => EffectiveJungleTileCount >= JungleTileThreshold &&
        (Cycle == null || Cycle.CurrentDepth != DepthLayer.Underworld);
    public bool SceneZoneGraveyard => EffectiveGraveyardTileCount >= GraveyardTileThreshold;
    public bool SceneZoneBeach => _sceneMetricsPlayerInOceanDepth;
    public void SetSceneMetricsTileCountsForTest(int evil, int blood, int holy, int honey)
    {
        EvilTileCountOverrideForTest = Mathf.Max(0, evil);
        BloodTileCountOverrideForTest = Mathf.Max(0, blood);
        HolyTileCountOverrideForTest = Mathf.Max(0, holy);
        HoneyBlockCountOverrideForTest = Mathf.Max(0, honey);
    }
    public void ClearSceneMetricsTileCountsForTest()
    {
        EvilTileCountOverrideForTest = -1;
        BloodTileCountOverrideForTest = -1;
        HolyTileCountOverrideForTest = -1;
        HoneyBlockCountOverrideForTest = -1;
    }
    public void SetSceneMetricsMixedTileCountsForTest(int jungle, int mushroom,
        int graveyard, int sunflower = 0)
    {
        JungleTileCountOverrideForTest = Mathf.Max(0, jungle);
        MushroomTileCountOverrideForTest = Mathf.Max(0, mushroom);
        GraveyardTileCountOverrideForTest = Mathf.Max(0, graveyard);
        SunflowerTileCountOverrideForTest = Mathf.Max(0, sunflower);
    }
    public void ClearSceneMetricsMixedTileCountsForTest()
    {
        JungleTileCountOverrideForTest = -1;
        MushroomTileCountOverrideForTest = -1;
        GraveyardTileCountOverrideForTest = -1;
        SunflowerTileCountOverrideForTest = -1;
    }
    public Vector3I NormalizeSceneMetricCountsForTest(int evil, int blood, int holy)
    {
        NormalizeSceneMetricCounts(ref evil, ref blood, ref holy);
        return new Vector3I(evil, blood, holy);
    }
    private static void NormalizeSceneMetricCounts(ref int evil, ref int blood, ref int holy)
    {
        if (holy < 0) holy = 0;
        if (evil < 0) evil = 0;
        if (blood < 0) blood = 0;
        int holyOriginal = holy;
        holy -= evil;
        holy -= blood;
        evil -= holyOriginal;
        blood -= holyOriginal;
        if (holy < 0) holy = 0;
        if (evil < 0) evil = 0;
        if (blood < 0) blood = 0;
    }
    // Vanilla SceneMetrics.SnowTileMax = 6000 used by Main.snowing.
    public const int SnowTileMax = 6000;
    public int SnowTileCountOverrideForTest { get; set; } = -1;
    public int EffectiveSnowTileCount => SnowTileCountOverrideForTest >= 0
        ? SnowTileCountOverrideForTest : _playerSnowTileCount;
    /// <summary>Vanilla SceneMetrics.SurfaceAtmospherics (mapped to local surface layer/sky).</summary>
    public bool SurfaceAtmospherics => Cycle == null || Cycle.CurrentDepth == DepthLayer.Surface;
    public int RainAnyDangerOverrideForTest { get; set; } = -1;
    public float RainViewportWidthOverrideForTest { get; set; } = -1f;
    public int WaterStyleFountainOverrideForTest { get; set; } = -1;
    public int CurrentWaterStyle { get; private set; }

    private static readonly Dictionary<string, int> FountainColors = new()
    {
        ["PureWaterFountain"] = 0,
        ["DesertWaterFountain"] = 12,
        ["JungleWaterFountain"] = 3,
        ["IcyWaterFountain"] = 5,
        ["CorruptWaterFountain"] = 2,
        ["CrimsonWaterFountain"] = 10,
        ["HallowedWaterFountain"] = 4,
        ["BloodWaterFountain"] = 9,
        ["CavernFountain"] = 8,
        ["OasisFountain"] = 6,
    };

    /// <summary>Vanilla SceneMetrics.ActiveFountainColor within the 169x124 planar scan.</summary>
    public int FindActiveFountainColor()
    {
        if (WaterStyleFountainOverrideForTest >= 0) return WaterStyleFountainOverrideForTest;
        var tree = GetTree();
        var main = MainScene;
        if (tree == null || main == null) return -1;
        Vector3? origin = null;
        if (main.Terrain != null && main.Player != null &&
            GodotObject.IsInstanceValid(main.Player))
            origin = main.Terrain.ToLocal(main.Player.GlobalPosition);
        // Vanilla SceneMetrics.ScanOnScreenTiles iterates x ascending then y ascending
        // (top->bottom); the last active fountain tile wins. Reconcile to 3D: prefer the
        // greatest local X, then the lowest local Y (downward in tile space).
        int foundColor = -1;
        float bestX = float.NegativeInfinity;
        float bestY = float.PositiveInfinity;
        foreach (Node node in tree.GetNodesInGroup("switchable_furniture"))
        {
            if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item) ||
                item.IsQueuedForDeletion() || item.LightOff) continue;
            if (!FountainColors.TryGetValue(item.FurnitureId, out int color)) continue;
            if (origin is Vector3 local && main.Terrain != null)
            {
                Vector3 itemLocal = main.Terrain.ToLocal(item.GlobalPosition);
                if (Mathf.Abs(itemLocal.X - local.X) > 84.5f ||
                    Mathf.Abs(itemLocal.Y - local.Y) > 62.5f ||
                    Mathf.Abs(itemLocal.Z - local.Z) > 1f) continue;
                if (itemLocal.X < bestX - 0.0001f ||
                    (Mathf.Abs(itemLocal.X - bestX) <= 0.0001f && itemLocal.Y >= bestY))
                    continue;
                bestX = itemLocal.X;
                bestY = itemLocal.Y;
                foundColor = color;
            }
            else
            {
                foundColor = color;
            }
        }
        return foundColor;
    }

    /// <summary>Test helper: spawn a real switchable fountain fixture at a local position.</summary>
    public Node? SpawnFountainForTest(string furnitureId, Vector3 localPos, bool lightOff)
    {
        var main = MainScene;
        if (main?.Terrain == null) return null;
        var cell = new Vector3I(Mathf.FloorToInt(localPos.X),
            Mathf.FloorToInt(localPos.Y), Mathf.FloorToInt(localPos.Z));
        var item = PlacedHouseItem.SpawnSwitchableFixture(main, furnitureId, cell, false);
        if (item != null)
        {
            item.Position = main.Terrain.ToGlobal(localPos);
            if (lightOff) item.ApplyFixtureState(true, false);
        }
        return item;
    }

    private bool IsBelowSurfaceForWaterStyle()
    {
        var main = MainScene;
        if (main?.Terrain == null || main.Player == null ||
            !GodotObject.IsInstanceValid(main.Player)) return false;
        Vector3 local = main.Terrain.ToLocal(main.Player.GlobalPosition);
        int surface = BiomeDetector.GetPlayableSurfaceHeight(
            Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Z));
        return local.Y < surface;
    }

    /// <summary>Vanilla Main.CalculateWaterStyle 3D biome/depth mapping.</summary>
    public int CalculateWaterStyle()
    {
        int fountain = FindActiveFountainColor();
        if (fountain >= 0) return fountain;
        if (IsBloodMoon && Cycle?.IsNight == true) return 9;
        string biome = Cycle?.ActiveVisualBiome ?? "Forest";
        int bgStyle = _backgroundStyle;
        switch (bgStyle)
        {
            case 1:
            case 5:
                return 2;
            case 3:
                return 3;
            case 8:
            case 14:
                return 10;
            case 6:
            case 13:
                return 4;
            case 7:
                return 5;
            case 2:
                if (WorldPlan.RemixTerrainActive) return 6;
                return IsBelowSurfaceForWaterStyle() ? 12 : 6;
            case 4:
                return 13;
        }
        if (WorldPlan.RemixTerrainActive)
        {
            var main = MainScene;
            if (main?.Terrain != null && main.Player != null &&
                GodotObject.IsInstanceValid(main.Player))
            {
                Vector3 local = main.Terrain.ToLocal(main.Player.GlobalPosition);
                int vx = Mathf.FloorToInt(local.X), vz = Mathf.FloorToInt(local.Z);
                int surface = BiomeDetector.GetPlayableSurfaceHeight(vx, vz);
                int rockDepth = WorldFeatures.GetRockLayerDepth(vx, vz);
                if (local.Y < surface - rockDepth) return 7;
                if (local.Y < surface) return 8;
                return 0;
            }
            return 0;
        }
        if (IsBelowSurfaceForWaterStyle())
        {
            bool deep = false;
            var main = MainScene;
            if (main?.Terrain != null && main.Player != null &&
                GodotObject.IsInstanceValid(main.Player))
            {
                Vector3 local = main.Terrain.ToLocal(main.Player.GlobalPosition);
                int vx = Mathf.FloorToInt(local.X), vz = Mathf.FloorToInt(local.Z);
                int surface = BiomeDetector.GetPlayableSurfaceHeight(vx, vz);
                int rockDepth = WorldFeatures.GetRockLayerDepth(vx, vz);
                deep = local.Y < surface - rockDepth - 40f;
            }
            if (deep)
                return biome is "GlowingMushroom" or "Mushroom" or "Glowshroom" ? 7 : 8;
            return 7;
        }
        return 0;
    }

    public int CalculateWaterStyleForTest() => CalculateWaterStyle();
    public int CurrentWaterStyleForTest => CurrentWaterStyle;
    public float SandstormSeverityRollOverrideForTest { get; set; } = -1f;
    public int DeerclopsSnowOverrideForTest { get; set; } = -1;
    public int SnowTileBlockingOverrideForTest { get; set; } = -1;

    /// <summary>Vanilla NPC.IsADeerclopsNearScreen (active NPC type 668).</summary>
    public bool IsDeerclopsNearScreen()
    {
        if (DeerclopsSnowOverrideForTest >= 0) return DeerclopsSnowOverrideForTest > 0;
        var bosses = MainScene?.SpatialIndex?.ActiveBosses;
        if (bosses == null) return false;
        for (int i = bosses.Count - 1; i >= 0; i--)
        {
            var boss = bosses[i];
            if (boss == null || !GodotObject.IsInstanceValid(boss) || boss.IsDead) continue;
            if (boss.TypeId == "Deerclops") return true;
        }
        return false;
    }

    /// <summary>3D mapping of tile.wall != 0 at a voxel cell (any wall face).</summary>
    public bool HasAnyWallAtCell(Vector3I cell)
    {
        var walls = MainScene?.Walls;
        if (walls == null) return false;
        foreach (Vector3I normal in WallFaceNormals)
        {
            if (!string.IsNullOrEmpty(walls.GetWallId(cell - normal, normal)))
                return true;
        }
        return false;
    }
    private readonly float[] _rainDropScale = new float[RainDropPoolSize];
    private readonly int[] _rainDropType = new int[RainDropPoolSize];
    private readonly bool[] _rainDropVisible = new bool[RainDropPoolSize];
    // Vanilla Rain.position lives on the 2D screen/world-pixel plane (+X right, +Y down).
    // 3D drops are projected from this logical screen plane through the camera weather
    // plane each frame; lightweight physics and collision stay in vanilla pixel space.
    private readonly Vector2[] _rainDropScreenPosition = new Vector2[RainDropPoolSize];
    private MultiMeshInstance3D? _rainDropMesh;
    private MultiMesh? _rainDropMultiMesh;
    private ShaderMaterial? _rainDropShaderMaterial;
    private Texture2D? _rainDropTexture;
    private string _rainDropTexturePath = string.Empty;
    private bool _rainDropUsesAtlas;
    public float CurrentRainAtmo { get; private set; } = 1f;
    public int LastRainMaxActiveForTest { get; private set; }
    public int RainDropPoolCapacityForTest => RainDropPoolSize;
    private float _globalWorldSurfaceRow = float.NaN;
    /// <summary>Deterministic test hook: ignore terrain ground hits so the full
    /// NewRain cap can be filled/asserted without terrain-column variance.</summary>
    public bool RainGroundCollisionDisabledForTest { get; set; }
    // Vanilla Sandstorm.EmitDust palette tile groups:
    // 53/396/397, 112/400/398, 234/401/399, 116/403/402.
    public int SandstormDesertTileCountOverrideForTest { get; set; } = -1;
    public int SandstormTileBlockingOverrideForTest { get; set; } = -1;
    public int EffectiveDesertSandTileCount => SandstormDesertTileCountOverrideForTest >= 0
        ? SandstormDesertTileCountOverrideForTest : _playerDesertSandTileCount;
    public int SandstormEmitAttemptCountForTest =>
        _weatherOverlay?.SandstormEmitAttemptCount ?? 0;
    public int SandstormPassDivisorForTest => _weatherOverlay?.SandstormPassDivisor ?? 0;
    public int SandstormMaxExtraDustForTest => _weatherOverlay?.SandstormMaxExtraDust ?? 0;
    public bool IsSandstormSpawnBlockedForTest(Vector2 screenPoint) =>
        _weatherOverlay?.IsSandstormSpawnBlockedForTest(screenPoint) ?? false;
    public void AddSandParticleForTest(Vector2 position, float scale, Vector2 velocity) =>
        _weatherOverlay?.AddSandParticleForTest(position, scale, velocity);
    public float FirstSandDustScaleForTest => _weatherOverlay?.FirstSandDustScaleForTest ?? 0f;
    public Vector2 FirstSandDustVelocityForTest =>
        _weatherOverlay?.FirstSandDustVelocityForTest ?? Vector2.Zero;
    public int SandDustCountForTest => _weatherOverlay?.SandDustCount ?? 0;
    public int MaxDustToDrawForTest => _weatherOverlay?.LastMaxDustToDraw ??
        WeatherOverlay.ComputeMaxDustToDraw(GfxQuality);
    public float DustDensityCountForTest => _weatherOverlay?.LastDustDensityCount ?? 0f;
    public int ComputeMaxDustToDrawForTest(float gfxQuality) =>
        WeatherOverlay.ComputeMaxDustToDraw(gfxQuality);
    public float ComputeDustDensityCountForTest(int activeDust, int maxDustToDraw) =>
        WeatherOverlay.ComputeDustDensityCount(activeDust, maxDustToDraw);
    public void AddDustDensityProbeParticlesForTest(int count) =>
        _weatherOverlay?.AddDustDensityProbeParticlesForTest(count);
    public int PlayerSandstormYellowTileCount => _playerSandstormYellowTileCount;
    public int PlayerSandstormPurpleTileCount => _playerSandstormPurpleTileCount;
    public int PlayerSandstormCrimsonTileCount => _playerSandstormCrimsonTileCount;
    public int PlayerSandstormHallowTileCount => _playerSandstormHallowTileCount;
    public int PickSandstormPaletteIndexForTest(int roll) =>
        _weatherOverlay?.PickSandstormPaletteIndex(roll) ?? 0;
    public bool SnowingActiveForTest => _weatherOverlay?.SnowingActive ?? false;
    public int SnowDustTargetCountForTest => _weatherOverlay?.SnowDustTargetCount ?? 0;
    public int SnowDustCountForTest => _weatherOverlay?.SnowDustCount ?? 0;
    public float SnowDustSpawnChanceForTest => _weatherOverlay?.SnowDustSpawnChance ?? 0f;
    public float FirstSnowDustScaleForTest => _weatherOverlay?.FirstSnowDustScaleForTest ?? 0f;
    public Vector2 FirstSnowDustPositionForTest =>
        _weatherOverlay?.FirstSnowDustPositionForTest ?? Vector2.Zero;
    public Vector2 FirstSnowDustVelocityForTest =>
        _weatherOverlay?.FirstSnowDustVelocityForTest ?? Vector2.Zero;
    public float SnowPlayerVelocityYOffsetPixelsForTest =>
        _weatherOverlay?.SnowPlayerVelocityYOffsetPixelsForTest ?? 0f;
    public Vector2 LastSnowSpawnBasePositionForTest =>
        _weatherOverlay?.LastSnowSpawnBasePositionForTest ?? Vector2.Zero;
    public Vector2 LastSnowSpawnPositionForTest =>
        _weatherOverlay?.LastSnowSpawnPositionForTest ?? Vector2.Zero;
    public float SnowSpawnHorizontalOverrideForTest
    {
        get => _weatherOverlay?.SnowSpawnHorizontalOverrideForTest ?? -1f;
        set
        {
            if (_weatherOverlay != null)
                _weatherOverlay.SnowSpawnHorizontalOverrideForTest = value;
        }
    }
    public float DeerclopsBlizzardEffectForTest =>
        _weatherOverlay?.DeerclopsBlizzardEffectForTest ?? 0f;
    public bool AuroraOverlayActiveForTest => _weatherOverlay?.AuroraSkyActive ?? false;
    public bool AuroraOverlayLeavingForTest => _weatherOverlay?.AuroraSkyLeaving ?? false;
    public float AuroraOverlayOpacityForTest => _weatherOverlay?.AuroraOpacity ?? 0f;
    public Color AuroraOverlayLastSkyColorForTest =>
        _weatherOverlay?.AuroraLastSkyColor ?? Colors.Black;
    public bool AuroraSkyBackdropDrawEnabledForTest =>
        _weatherOverlay?.AuroraSkyBackdropDrawEnabledForTest ?? false;
    public bool AuroraViewportReadyForTest => _weatherOverlay?.AuroraViewportReadyForTest ?? false;
    public Vector2I AuroraViewportSizeForTest =>
        _weatherOverlay?.AuroraViewportSizeForTest ?? Vector2I.Zero;
    public bool SkyBackdropAuroraTextureReadyForTest =>
        MainScene?.DayCycleNode?.SkyBackdrop?.HasAuroraTexture == true;
    public float SkyBackdropAuroraStrengthForTest =>
        MainScene?.DayCycleNode?.SkyBackdrop?.AuroraOverlayStrength ?? 0f;
    public Vector2 AuroraMoonNormalizedPositionForTest =>
        _weatherOverlay?.AuroraMoonNormalizedPositionForTest ?? new Vector2(-10f, -10f);
    public float AuroraFullMoonOcclusionForVirtualPointForTest(Vector2 virtualPoint) =>
        _weatherOverlay?.AuroraFullMoonOcclusionForVirtualPointForTest(virtualPoint) ?? 1f;
    public Color SkyBackdropHorizonCloudTintForTest =>
        MainScene?.DayCycleNode?.SkyBackdrop?.HorizonCloudTint ?? Colors.White;
    public float SkyBackdropHorizonCloudStrengthForTest =>
        MainScene?.DayCycleNode?.SkyBackdrop?.HorizonCloudStrength ?? 0f;
    public Color ApplyAuroraTileColorForTest(Color color, float intensity) =>
        _weatherOverlay?.ApplyAuroraTileColor(color, intensity) ?? color;
    public Color ApplyAuroraSkyTileColor(Color color, float intensity) =>
        _weatherOverlay?.ApplyAuroraTileColor(color, intensity) ?? color;
    public Color ComputeTileColorFromSkiesForTest(Color skies) =>
        WeatherOverlay.ComputeTileColorFromSkies(skies);
    public Color BlockTileColorTintForTest => BlockPalette.TileColorTintForTest;
    public bool AuroraLayerReadyForTest => _weatherOverlay?.AuroraLayerReadyForTest ?? false;
    public bool AuroraRibbonLayersReadyForTest =>
        _weatherOverlay?.AuroraRibbonLayersReadyForTest ?? false;
    public string AuroraShaderCodeForTest =>
        _weatherOverlay?.AuroraShaderCodeForTest ?? string.Empty;
    public Texture2D? AuroraNoiseTextureForTest => _weatherOverlay?.AuroraNoiseTextureForTest;
    public Texture2D? AuroraShapeTextureForTest => _weatherOverlay?.AuroraShapeTextureForTest;
    public Vector4 AuroraShaderSpecificDataForRibbonForTest(int index) =>
        _weatherOverlay?.AuroraShaderSpecificDataForRibbonForTest(index) ?? Vector4.Zero;
    public Vector4 AuroraShaderSpecificDataForMoonPhaseForTest(int phase, int ribbonIndex) =>
        WeatherOverlay.AuroraShaderSpecificDataForMoonPhase(phase, ribbonIndex);
    public int AuroraOverlayRibbonCountForTest =>
        _weatherOverlay?.AuroraRibbonCountForCurrentPhase ?? 0;
    public float AuroraOverlaySaturationForTest =>
        _weatherOverlay?.AuroraSaturationForCurrentPhase ?? 0f;
    public float AuroraOverlayOpacityScaleForTest =>
        _weatherOverlay?.AuroraOpacityScaleForCurrentPhase ?? 0f;
    public void ResetAuroraOverlayForTest() => _weatherOverlay?.ResetAuroraStateForTest();
    public void SetAuroraOverlayOpacityForTest(float opacity) =>
        _weatherOverlay?.SetAuroraOpacityForTest(opacity);
    public void SetAuroraGlobalSecondsForTest(float seconds) =>
        _weatherOverlay?.SetAuroraGlobalSecondsForTest(seconds);
    public int AuroraRibbonCountForMoonPhaseForTest(int phase) =>
        WeatherOverlay.AuroraRibbonCountForMoonPhase(phase);
    public float AuroraSaturationForMoonPhaseForTest(int phase) =>
        WeatherOverlay.AuroraSaturationForMoonPhase(phase);
    public float AuroraOpacityScaleForMoonPhaseForTest(int phase) =>
        WeatherOverlay.AuroraOpacityScaleForMoonPhase(phase);
    public float AuroraVanillaNightTimeForTest(float minutes) =>
        WeatherOverlay.AuroraVanillaNightTime(minutes);
    public float ComputeAuroraDrawOpacityForTest(float minutes, float opacity) =>
        WeatherOverlay.ComputeAuroraDrawOpacity(minutes, opacity);
    public bool SnowScreenProjectionAvailableForTest => _weatherOverlay?.HasSnowProjection ?? false;
    public float WeatherProjectionDepthForTest =>
        _weatherOverlay?.WeatherProjectionDepthForTest ?? 4f;
    public Vector3 SnowScreenPointWorldForTest(Vector2 screenPoint) =>
        _weatherOverlay?.ProjectSnowScreenPointWorldForTest(screenPoint) ?? Vector3.Zero;
    public Vector3I SnowScreenPointCellForTest(Vector2 screenPoint) =>
        _weatherOverlay?.ProjectSnowScreenPointVoxelForTest(screenPoint) ??
        new Vector3I(int.MinValue, int.MinValue, int.MinValue);
    public Vector3I SnowRawScreenPointCellForTest(Vector2 screenPoint) =>
        _weatherOverlay?.ProjectSnowRawScreenPointVoxelForTest(screenPoint) ??
        new Vector3I(int.MinValue, int.MinValue, int.MinValue);
    public bool IsSnowScreenPointBlockedForTest(Vector2 screenPoint) =>
        _weatherOverlay?.IsSnowScreenPointBlockedForTest(screenPoint) ?? false;
    public bool IsSnowSolidCollisionAtScreenForTest(Vector2 screenPoint) =>
        _weatherOverlay?.IsSnowSolidCollisionAtScreenForTest(screenPoint) ?? false;
    public Godot.Collections.Array<Vector3I> SnowScreenRectCellsForTest(Vector2 center,
        float width = 10f, float height = 10f) =>
        _weatherOverlay?.SnowScreenRectCellsForTest(center, width, height) ??
        new Godot.Collections.Array<Vector3I>();
    public bool SpawnSnowParticleForTest() => _weatherOverlay?.SpawnSnowParticleForTest() ?? false;
    public void ClearWeatherParticlesForTest() => _weatherOverlay?.ClearWeatherParticlesForTest();
    public void AddSnowParticleForTest(Vector2 position, float scale, Vector2 velocity) =>
        _weatherOverlay?.AddSnowParticleForTest(position, scale, velocity);
    public void AddSnowParticleWithFadeInForTest(Vector2 position, float scale,
        Vector2 velocity, float fadeIn) =>
        _weatherOverlay?.AddSnowParticleForTest(position, scale, velocity, fadeIn);
    // Vanilla SceneMetrics thresholds: 1500 normally, 300 when WorldGen.Skyblock.lowTiles.
    public const int SnowTileNormalThreshold = 1500;
    public const int SnowTileSkyblockThreshold = 300;
    public const int DesertTileNormalThreshold = 1500;
    public const int DesertTileSkyblockThreshold = 300;
    public int SnowTileThreshold => WorldPlan.SkyblockLowTiles
        ? SnowTileSkyblockThreshold
        : SnowTileNormalThreshold;
    public int DesertTileThreshold => WorldPlan.SkyblockLowTiles
        ? DesertTileSkyblockThreshold
        : DesertTileNormalThreshold;
    public float SnowCoverageOverrideForTest { get; set; } = -1f;

    private static int RollInt(int maxExclusive) =>
        GD.RandRange(0, Math.Max(0, maxExclusive - 1));

    private static int RollRange(int minInclusive, int maxExclusive) =>
        GD.RandRange(minInclusive, Math.Max(minInclusive, maxExclusive - 1));

    private bool HasPlayerWith120MaxLife()
    {
        var player = MainScene?.Player;
        return player != null && GodotObject.IsInstanceValid(player) &&
            player.HealthMax >= WindMinLifeForFullWind;
    }

    private void BuildWeatherAtmosphere()
    {
        // Vanilla WorldGen.RandomizeWeather / FinishSetup seeded world weather:
        // numClouds 10..199, non-zero wind within +-0.35, cloudBGActive negative delay.
        var rng = new RandomNumberGenerator
        {
            Seed = WorldPlan.HashSeed(WorldPlan.Seed, 0xEA7121u),
        };
        NumClouds = Mathf.RoundToInt(rng.RandfRange(10f, 199f));
        _numCloudsTemp = NumClouds;
        _weatherCounter = Mathf.RoundToInt(rng.RandfRange(3600f, 10799f));
        float initialWind = 0f;
        while (initialWind == 0f)
            initialWind = rng.RandfRange(0f, 0.35f) * (rng.RandiRange(0, 1) * 2 - 1);
        WindSpeedCurrent = initialWind;
        WindSpeedTarget = initialWind;
        _windCounterTicks = Mathf.RoundToInt(rng.RandfRange(900f, 2700f));
        _extremeWindCounterTicks = Mathf.RoundToInt(rng.RandfRange(10f, 30f));
        _cloudBgActiveTicks = -Mathf.RoundToInt(rng.RandfRange(8640f, 86399f));
        CloudBackgroundAlpha = 0f;
        RainTime = 0;
        MaxRaining = 0f;
        CloudAlpha = 0f;
        IsRaining = false;
        _windyDayMusic = false;
        _stormMusic = false;

        _weatherCanvas = new CanvasLayer
        {
            Name = "WeatherOverlayLayer",
            Layer = -1,
        };
        AddChild(_weatherCanvas);
        _weatherOverlay = new WeatherOverlay
        {
            Name = "WeatherOverlay",
            Manager = this,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _weatherCanvas.AddChild(_weatherOverlay);
        BuildBlizzardAudio();
        BuildRainSplashPool();
        if (WorldPlan.RainsForAYearWorld)
            ApplyRainsForAYearSeed();
        LoadWeatherState();
    }

    private void BuildRainSplashPool()
    {
        const int splashPoolSize = 48;
        for (int i = 0; i < _rainDropScale.Length; i++)
            _rainDropScale[i] = 1f;
        _rainSplashMesh = new QuadMesh { Size = Vector2.One };
        for (int i = 0; i < splashPoolSize; i++)
        {
            var node = new MeshInstance3D
            {
                Name = $"RainSplash{i}",
                Mesh = _rainSplashMesh,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(node);
            _rainSplashes.Add(new RainSplashParticle { Node = node });
        }
    }

    private StandardMaterial3D GetRainSplashMaterial(int dustType, int sub)
    {
        int key = dustType * 3 + sub;
        if (_rainSplashMaterialCache.TryGetValue(key, out var cached)) return cached;
        _rainSplashAtlas ??= LocalAssets.RawImage("Dust");
        StandardMaterial3D? material = null;
        if (_rainSplashAtlas != null && !_rainSplashAtlas.IsEmpty())
        {
            int column = dustType % 100;
            int band = dustType / 100;
            var region = new Rect2I(column * 10, (band * 3 + sub) * 10, 8, 8);
            if (region.Position.X + region.Size.X <= _rainSplashAtlas.GetWidth() &&
                region.Position.Y + region.Size.Y <= _rainSplashAtlas.GetHeight())
            {
                // StandardMaterial3D ignores AtlasTexture remapping in 3D, so bake
                // each vanilla 8x8 Dust.png water frame like VanillaDustBurst.
                var frame = _rainSplashAtlas.GetRegion(region);
                material = new StandardMaterial3D
                {
                    AlbedoTexture = ImageTexture.CreateFromImage(frame),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Nearest,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                    BillboardKeepScale = true,
                    CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                    // Vanilla dust is drawn after tiles, so terrain/grass never occludes it.
                    NoDepthTest = true,
                };
            }
        }
        if (material == null)
        {
            material = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.72f, 0.86f, 1f, 0.78f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            };
        }
        _rainSplashMaterialCache[key] = material;
        return material;
    }

    public static string WeatherStatePath(string worldName) =>
        WorldFile.GetWorldDataPath(worldName).PathJoin("world_weather.json");

    private void MarkWeatherSaveDirty() => _weatherSaveDirty = true;

    /// <summary>
    /// Persists weather inside world_state.json (vanilla WorldFile fields: rain/rainTime/
    /// maxRaining, wind target, numClouds, cloudBGActive, sandstorm, slime rain).
    /// WorldPersistence.Save captures CaptureWeatherSave() through its Weather DTO field.
    /// </summary>
    public void SaveWeatherState()
    {
        var main = MainScene;
        if (main == null || !GodotObject.IsInstanceValid(main)) return;
        if (main.Network is { IsClient: true }) return;
        string worldName = main.WorldName;
        if (string.IsNullOrEmpty(worldName)) return;
        try
        {
            main.Persistence?.Save(worldName, main);
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Weather] Failed to save weather state: {ex.Message}");
        }
    }

    internal void OnWeatherPersisted()
    {
        WeatherSaveWriteCount++;
        _weatherSaveDirty = false;
        var main = MainScene;
        if (main == null || !GodotObject.IsInstanceValid(main) ||
            string.IsNullOrEmpty(main.WorldName)) return;
        string legacy = WeatherStatePath(main.WorldName);
        if (File.Exists(legacy))
        {
            try { File.Delete(legacy); } catch { /* best effort legacy cleanup */ }
        }
    }

    internal void OnWeatherLoaded() => WeatherSaveLoadCount++;

    /// <summary>
    /// Backward-compatible legacy read of world_weather.json from pre-merge saves.
    /// Embedded world_state.json Weather data is restored by WorldPersistence.Load.
    /// A missing world_state.json means a brand-new/reset world so stale legacy files
    /// are discarded for test isolation.
    /// </summary>
    public void LoadWeatherState()
    {
        var main = MainScene;
        if (main == null || !GodotObject.IsInstanceValid(main)) return;
        if (main.Network is { IsClient: true }) return;
        string worldName = main.WorldName;
        if (string.IsNullOrEmpty(worldName)) return;
        string path = WeatherStatePath(worldName);
        if (!File.Exists(path)) return;
        string statePath = WorldPersistence.GetStatePath(worldName);
        if (!File.Exists(statePath))
        {
            try { File.Delete(path); } catch { /* best effort cleanup */ }
            return;
        }
        try
        {
            using (var stateDoc = JsonDocument.Parse(File.ReadAllText(statePath)))
            {
                if (stateDoc.RootElement.ValueKind == JsonValueKind.Object &&
                    stateDoc.RootElement.TryGetProperty("Weather", out var weather) &&
                    weather.ValueKind != JsonValueKind.Null)
                    return;
            }
            var data = JsonSerializer.Deserialize<WeatherSaveData>(File.ReadAllText(path));
            if (data == null) return;
            RestoreWeatherSave(data);
            OnWeatherLoaded();
        }
        catch (Exception ex)
        {
            GD.PushWarning($"[Weather] Failed to load weather state: {ex.Message}");
        }
    }

    public override void _ExitTree()
    {
        _weatherSaveDirty = true;
        base._ExitTree();
    }

    private void BuildBlizzardAudio()
    {
        _weatherAudioEnabled = DisplayServer.GetName() != "headless";
        string bus = AudioServer.GetBusIndex("Ambient") >= 0 ? "Ambient" : "Master";
        _blizzardStrong = CreateLoopingAmbient("res://resources/sounds/blizzard_strong_loop.wav",
            "BlizzardStrongLoop", bus);
        _blizzardInside = CreateLoopingAmbient("res://resources/sounds/blizzard_inside_building_loop.wav",
            "BlizzardInsideBuildingLoop", bus);
    }

    private AudioStreamPlayer? CreateLoopingAmbient(string path, string name, string bus)
    {
        if (!ResourceLoader.Exists(path)) return null;
        var stream = GD.Load<AudioStream>(path);
        if (stream == null) return null;
        if (stream is AudioStreamWav wav)
        {
            wav.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
            wav.LoopBegin = 0;
            wav.LoopEnd = Mathf.RoundToInt(wav.GetLength() * wav.MixRate);
        }
        var player = new AudioStreamPlayer { Name = name, Stream = stream, VolumeLinear = 0f, Bus = bus };
        AddChild(player);
        return player;
    }

    private void ApplyBlizzardLoop(AudioStreamPlayer? player, float volume)
    {
        if (player == null) return;
        float effective = volume * Mathf.Clamp(GameSettings.AmbientVolume, 0f, 1f);
        player.VolumeLinear = effective;
        if (!_weatherAudioEnabled) return;
        if (effective > 0.0005f)
        {
            if (!player.Playing) player.Play();
        }
        else if (player.Playing)
        {
            player.Stop();
        }
    }

    private void UpdateBlizzardAudio(float dt)
    {
        float ticks = dt * 60f;
        _blizzardSoundVolume = Mathf.MoveToward(_blizzardSoundVolume, BlizzardActive ? 1f : 0f, 0.01f * ticks);
        float cloud = Mathf.Clamp(CloudAlpha * 2f, 0f, 1f);
        float outside = Cycle == null || Cycle.CurrentDepth == DepthLayer.Surface ? 1f : 0f;
        float weighted = cloud * outside;
        // SoundID.BlizzardStrongLoop has vanilla WithVolume(0.5f).
        BlizzardStrongVolume = weighted * _blizzardSoundVolume * 0.5f;
        BlizzardInsideVolume = (1f - weighted) * _blizzardSoundVolume;
        ApplyBlizzardLoop(_blizzardStrong, BlizzardStrongVolume);
        ApplyBlizzardLoop(_blizzardInside, BlizzardInsideVolume);
    }

    public void StartSandstorm()
    {
        MarkWeatherSaveDirty();
        SandstormHappening = true;
        _sandstormTimeLeftTicks = GD.RandRange(
            (int)SandstormDurationMinimumTicks, (int)SandstormDurationMaximumTicks);
        ChangeSandstormSeverityIntentions();
    }

    public void StopSandstorm()
    {
        MarkWeatherSaveDirty();
        SandstormHappening = false;
        _sandstormTimeLeftTicks = 0f;
        ChangeSandstormSeverityIntentions();
    }

    public int SandstormSeverityIntentChangeCount { get; private set; }
    public float SandstormSeverityIntentChanceForTest(float seconds) =>
        1f - Mathf.Pow(1f - 1f / 18000f, Mathf.Max(0f, seconds * 60f));

    private void ChangeSandstormSeverityIntentions()
    {
        SandstormSeverityIntentChangeCount++;
        MarkWeatherSaveDirty();
        if (SandstormHappening)
        {
            SandstormIntendedSeverity = 0.4f + GD.Randf();
        }
        else if (RollInt(3) == 0)
        {
            SandstormIntendedSeverity = 0f;
        }
        else
        {
            SandstormIntendedSeverity = GD.Randf() * 0.3f;
        }
    }

    /// <summary>
    /// Vanilla Main.StartRain: coin rain luck roll (RollLuck(25) / guaranteeCoinRain,
    /// LegacyWorldGen.93 broadcast and coinRain ticks scaled by horizontal world size),
    /// rainTime 8h..24h plus geometric hour bonuses and a 1.0..1.5 multiplier, then
    /// ChangeRain() sets maxRaining (strategy depends on cloudBGActive/numClouds).
    /// </summary>
    public void StartRain() => StartRain(false, -1f, false);

    public void StartRain(bool instant, float strengthOverride) => StartRain(instant, strengthOverride, false);

    public void StartRain(bool instant, float strengthOverride, bool guaranteeCoinRain) =>
        StartRainInternal(instant, strengthOverride, guaranteeCoinRain, allowCoinRain: true);

    private void StartRainInternal(bool instant, float strengthOverride, bool guaranteeCoinRain, bool allowCoinRain)
    {
        if (allowCoinRain && !WorldPlan.RemixTerrainActive && !IsRaining)
        {
            // Vanilla: int range = Player.GetPlayerWithHighestLuck().RollLuck(25);
            int range = CoinRainLuckRollOverrideForTest >= 0
                ? CoinRainLuckRollOverrideForTest
                : (MainScene?.Player?.RollLuck(25) ?? -1);
            if (range == 0 || guaranteeCoinRain)
            {
                VanillaChat.Push(MainScene, VanillaChat.Text("Legacy.LegacyWorldGen.93"),
                    Color.Color8(255, 200, 150));
                CoinRain = (int)(RollRange(75, 151) * 100 * 100 * WorldPlan.HorizontalScale);
            }
        }
        int dayTicks = 86400;
        int hourTicks = dayTicks / 24;
        int duration;
        if (RainDurationOverrideForTest >= 0)
        {
            duration = RainDurationOverrideForTest;
        }
        else
        {
            duration = RollRange(hourTicks * 8, dayTicks);
            if (RollInt(3) == 0) duration += RollRange(0, hourTicks);
            if (RollInt(4) == 0) duration += RollRange(0, hourTicks * 2);
            if (RollInt(5) == 0) duration += RollRange(0, hourTicks * 2);
            if (RollInt(6) == 0) duration += RollRange(0, hourTicks * 3);
            if (RollInt(7) == 0) duration += RollRange(0, hourTicks * 4);
            if (RollInt(8) == 0) duration += RollRange(0, hourTicks * 5);
            float multiplier = 1f;
            if (RollInt(2) == 0) multiplier += 0.05f;
            if (RollInt(3) == 0) multiplier += 0.1f;
            if (RollInt(4) == 0) multiplier += 0.15f;
            if (RollInt(5) == 0) multiplier += 0.2f;
            duration = (int)(duration * multiplier);
        }
        if (!IsRainingForever)
            RainTime = duration;
        ChangeRain(instant, strengthOverride);
        IsRaining = true;
        SyncRainVisualState();
        UpdateWindyDayState();
        MarkWeatherSaveDirty();
    }

    /// <summary>Vanilla Main.rainTime >= 5184000 (WorldGen.SecretSeed.DoRainsForAYear sets 1892160000).</summary>
    public const double RainingForeverThresholdTicks = 5184000.0;
    public const double RainingForAYearTicks = 1892160000.0;
    public bool IsRainingForever => RainTime >= RainingForeverThresholdTicks;

    /// <summary>Vanilla Main.StopRain: no-op while IsRainingForever.</summary>
    public void StopRain() => StopRain(false);

    public void StopRain(bool instant)
    {
        if (IsRainingForever) return;
        RainTime = 0;
        IsRaining = false;
        MaxRaining = 0f;
        CoinRain = 0;
        if (instant)
            CloudAlpha = 0f;
        SyncRainVisualState();
        UpdateWindyDayState();
        MarkWeatherSaveDirty();
    }

    /// <summary>
    /// Vanilla WorldGen.SecretSeed.DoRainsForAYear: rainTime = 1892160000, raining = true,
    /// ChangeRain(instant: true), then numClouds = 200 (non-moreLightning branch).
    /// </summary>
    private void ApplyRainsForAYearSeed()
    {
        RainTime = RainingForAYearTicks;
        IsRaining = true;
        if (WorldPlan.MoreLightningWorld)
        {
            NumClouds = 200;
            ChangeRain(instant: true, 1f);
            CloudAlpha = 0.9f;
            WindSpeedTarget = 0.8f * (RollInt(2) != 0 ? 1f : -1f);
        }
        else
        {
            ChangeRain(instant: true);
            NumClouds = 200;
        }
        _numCloudsTemp = 200;
        SyncRainVisualState();
        UpdateWindyDayState();
    }

    /// <summary>Vanilla Main.ChangeRain: maxRaining range depends on overcast/cloud cover.</summary>
    public void ChangeRain() => ChangeRain(false, -1f);

    public void ChangeRain(bool instant) => ChangeRain(instant, -1f);

    public void ChangeRain(bool instant, float strengthOverride)
    {
        float val;
        if (strengthOverride >= 0f)
        {
            val = strengthOverride;
        }
        else if (RainStrengthOverrideForTest >= 0f)
        {
            val = RainStrengthOverrideForTest;
        }
        else if (_cloudBgActiveTicks >= 1f || NumClouds > 150)
        {
            val = RollInt(3) != 0 ? RollRange(40, 91) * 0.01f : RollRange(20, 91) * 0.01f;
        }
        else if (NumClouds > 100)
        {
            val = RollInt(3) != 0 ? RollRange(20, 61) * 0.01f : RollRange(10, 71) * 0.01f;
        }
        else
        {
            val = RollInt(3) != 0 ? RollRange(5, 31) * 0.01f : RollRange(5, 41) * 0.01f;
        }
        if (IsRainingForever)
            val = Mathf.Max(val, 0.1f);
        MaxRaining = val;
        if (instant)
            CloudAlpha = MaxRaining;
        SyncRainVisualState();
        UpdateWindyDayState();
        MarkWeatherSaveDirty();
    }

    private void SyncRainVisualState()
    {
        if (_rainContainer != null)
            _rainContainer.Visible = CloudAlpha > 0f;
        if (Cycle != null)
            Cycle.RainActive = CloudAlpha > 0f;
        _weatherOverlay?.QueueRedraw();
    }

    private const int RainDropPoolSize = 750;

    private void BuildRainStreakPool()
    {
        _rainDropTexture = LocalAssets.Image("weather/Rain");
        _rainDropTexturePath = _rainDropTexture?.ResourcePath ?? string.Empty;
        _rainDropMultiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            InstanceCount = RainDropPoolSize,
            VisibleInstanceCount = 0,
            Mesh = new QuadMesh { Size = new Vector2(0.03f, 0.60f) },
        };
        Material material;
        var shader = ResourceLoader.Exists("res://src/world/rain_streak.gdshader")
            ? GD.Load<Shader>("res://src/world/rain_streak.gdshader") : null;
        if (_rainDropTexture != null && shader != null)
        {
            _rainDropShaderMaterial = new ShaderMaterial { Shader = shader };
            _rainDropShaderMaterial.SetShaderParameter("rain_tex", _rainDropTexture);
            _rainDropUsesAtlas = true;
            material = _rainDropShaderMaterial;
        }
        else
        {
            _rainDropUsesAtlas = false;
            material = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.68f, 0.84f, 1f, 0.55f),
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            };
        }
        _rainDropMesh = new MultiMeshInstance3D
        {
            Name = "RainDropMultiMesh",
            Multimesh = _rainDropMultiMesh,
            MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // Drops are placed on the camera-facing weather plane, which can be far from
            // the old player-relative container origin; keep a generous culling box.
            CustomAabb = new Aabb(new Vector3(-10000f, -10000f, -10000f),
                new Vector3(20000f, 20000f, 20000f)),
        };
        _rainContainer.AddChild(_rainDropMesh);
        for (int i = 0; i < RainDropPoolSize; i++)
        {
            _rainDropVisible[i] = false;
            _rainDropScreenPosition[i] = new Vector2(
                (float)GD.RandRange(-600f, 600f), (float)GD.RandRange(-100f, 0f));
            _rainDropType[i] = 0;
            _rainDropMultiMesh.SetInstanceTransform(i, Transform3D.Identity);
            _rainDropMultiMesh.SetInstanceCustomData(i, new Color(0, 0, 0, 1));
        }
    }

    private bool ResetRainDrop(int index, WeatherPlaneMapping? mapping, VoxelTool? tool)
    {
        if (index < 0 || index >= RainDropPoolSize) return false;
        Vector2 viewport = GetRainScreenPlaneSize();
        // Vanilla Rain.MakeRain: X spans screenPosition.X - 600 .. + screenWidth + 600,
        // shifted by -windSpeedCurrent * 15 * 40 - player.velocity.X * 40 px and start
        // margin + |player.velocity.Y|*30 when rising; Y is 20..100 px above screen top.
        float margin = 600f;
        var player = MainScene?.Player;
        if (player != null && GodotObject.IsInstanceValid(player) &&
            player.Velocity.Y > 0.0001f)
        {
            float vyPx = player.Velocity.Y / PlayerMovementRules.PxPerTickToWorldPerSec;
            margin += Mathf.Abs(vyPx) * 30f;
        }
        float x = (float)GD.RandRange(-margin, viewport.X + margin) -
            WindSpeedCurrent * 15f * 40f;
        if (player != null && GodotObject.IsInstanceValid(player))
        {
            float vxPx = player.Velocity.X / PlayerMovementRules.PxPerTickToWorldPerSec;
            x += vxPx * 40f;
        }
        float y = -(float)GD.RandRange(20, 100);
        Vector2 spawnScreen = new(x, y);
        // Vanilla MakeRain tile lookup: num4 = (int)vector.X/16, num5 = (int)vector.Y/16,
        // clamped to [0, maxTilesX-1] / [0, maxTilesY-1]; skip when active solid tile or
        // wall (Remix ignores solid/wall). The explicit 16px tile index maps back to the
        // representative 3D voxel cell at the camera weather plane.
        if (!WorldPlan.RemixTerrainActive && mapping != null)
        {
            mapping.TryScreenPointToVanillaTile(spawnScreen, out Vector2I tile);
            tile = new Vector2I(
                Math.Clamp(tile.X, 0, WeatherPlaneMapping.VanillaMaxTilesX() - 1),
                Math.Clamp(tile.Y, 0, WeatherPlaneMapping.VanillaMaxTilesY() - 1));
            if (mapping.TryVanillaTileToCell(tile, out Vector3I cell))
            {
                if (HasAnyWallAtCell(cell)) return false;
                var terrain = MainScene?.Terrain;
                if (terrain != null && tool != null)
                {
                    tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
                    if (WorldPlan.IsWithinWorldBounds(cell.X, cell.Y, cell.Z) &&
                        Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                        return false;
                }
            }
        }
        _rainDropScreenPosition[index] = spawnScreen;
        // Vanilla Rain.NewRain/NewRainForced: per-drop scale 1 + rand(-20,21)*0.01
        // and type = Main.waterStyle * 3 + rand.Next(3) (Rain.png frames 0..41).
        _rainDropScale[index] = 1f + RollRange(-20, 21) * 0.01f;
        _rainDropType[index] = Mathf.Clamp(CurrentWaterStyle, 0, 13) * 3 + RollRange(0, 3);
        return true;
    }

    /// <summary>Vanilla NPC.AnyDanger(quickBossNPCCheck: true) 3D subset.</summary>
    public bool RainAnyDanger()
    {
        if (RainAnyDangerOverrideForTest >= 0) return RainAnyDangerOverrideForTest > 0;
        var main = MainScene;
        if (main == null) return false;
        if (MoonEventActive || !string.IsNullOrEmpty(ActiveInvasion)) return true;
        return main.SpatialIndex?.HasAnyLiveBoss() == true;
    }

    public float RainDropScaleForTest(int index) =>
        index >= 0 && index < _rainDropScale.Length ? _rainDropScale[index] : 0f;
    public int RainDropTypeForTest(int index) =>
        index >= 0 && index < _rainDropType.Length ? _rainDropType[index] : -1;
    public int DustWaterTypeForStyleForTest(int waterStyle) => DustWaterTypeForStyle(waterStyle);
    public void SpawnRainSplashAtScreenForTest(Vector2 dustScreenPosition,
        Vector2 rainVelocityPx) => SpawnRainSplashAtScreen(dustScreenPosition, rainVelocityPx);
    public void AdvanceRainSplashesForTest(float seconds) =>
        UpdateRainSplashes(Mathf.Max(0f, seconds));
    public bool RainDropVisibleForTest(int index) =>
        index >= 0 && index < RainDropPoolSize && _rainDropVisible[index];
    public Vector2 RainDropScreenPositionForTest(int index) =>
        index >= 0 && index < RainDropPoolSize
            ? _rainDropScreenPosition[index] : Vector2.Zero;
    public Vector3 RainDropPositionWorldForTest(int index) =>
        index >= 0 && index < RainDropPoolSize &&
        TryProjectRainScreenPoint(_rainDropScreenPosition[index], GetRainScreenPlaneSize(),
            out Vector3 world) ? world : Vector3.Zero;
    public Vector2 RainScreenPlaneSizeForTest => GetRainScreenPlaneSize();
    public int OceanBandStartXForTest => WorldPlan.OceanStartX;
    public Rect2 RainWetProbeRectForTest(Vector2 position) =>
        WetProbeRect(position);
    public Vector3 ProjectRainScreenPointWorldForTest(Vector2 screenPoint) =>
        TryProjectRainScreenPoint(screenPoint, GetRainScreenPlaneSize(), out Vector3 world)
            ? world : Vector3.Zero;
    public Vector3I ProjectRainScreenPointVoxelForTest(Vector2 screenPoint)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null ||
            !TryProjectRainScreenPoint(screenPoint, GetRainScreenPlaneSize(), out Vector3 world))
            return new Vector3I(int.MinValue, int.MinValue, int.MinValue);
        Vector3 local = terrain.ToLocal(world);
        return new Vector3I(Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
    }
    public int SpawnRainDropAtScreenForTest(Vector2 screenPosition, float scale, int type)
    {
        if (_rainContainer == null) return -1;
        for (int i = 0; i < RainDropPoolSize; i++)
        {
            if (_rainDropVisible[i]) continue;
            _rainDropVisible[i] = true;
            _rainDropScreenPosition[i] = screenPosition;
            _rainDropScale[i] = scale;
            _rainDropType[i] = type;
            return i;
        }
        return -1;
    }
    public int SpawnRainDropAtWorldForTest(Vector3 worldPosition, float scale, int type)
    {
        if (_rainContainer == null) return -1;
        if (!TryProjectWorldRainScreen(worldPosition, GetRainScreenPlaneSize(),
                out Vector2 screenPosition))
            return -1;
        return SpawnRainDropAtScreenForTest(screenPosition, scale, type);
    }

    private void SpawnRainSplashAtScreen(Vector2 dustScreenPosition, Vector2 rainVelocityPx) =>
        SpawnRainSplashCore(dustScreenPosition, rainVelocityPx);

    public void SpawnRainSplashForTest(Vector3 worldPosition, Vector2 rainVelocityPx)
    {
        // Legacy world hook: convert world point to the logical dust screen anchor.
        if (TryProjectWorldRainScreen(worldPosition, GetRainScreenPlaneSize(),
                out Vector2 screenPosition))
            SpawnRainSplashCore(screenPosition, rainVelocityPx);
        else
            SpawnRainSplashCore(new Vector2(640f, 360f), rainVelocityPx);
    }

    private void SpawnRainSplashCore(Vector2 dustScreenPosition, Vector2 rainVelocityPx)
    {
        // Vanilla Rain.Update: rand.Next(100) < gfxQuality * 100f.
        float gfx = Mathf.Clamp(GfxQuality, 0f, 1f);
        int gfxRoll = RainSplashRollOverrideForTest >= 0
            ? RainSplashRollOverrideForTest : RollRange(0, 100);
        if (gfxRoll >= gfx * 100f)
        {
            RainSplashGfxRejectedCount++;
            return;
        }
        if (_rainSplashes.Count == 0) return;
        Vector2 screenSize = GetRainScreenPlaneSize();
        if (!TryProjectRainScreenPoint(dustScreenPosition, screenSize, out Vector3 dustWorld))
            return;
        int index = _rainSplashCursor;
        _rainSplashCursor = (_rainSplashCursor + 1) % _rainSplashes.Count;
        var splash = _rainSplashes[index];
        int dustType = DustWaterTypeForStyle(CurrentWaterStyle);
        int sub = RollRange(0, 3);
        // Dust.NewDust random velocity + water-type special branch, then Rain.Update
        // overrides: alpha=38, velocity *= 0.1, += -rainVelocity * 0.025, Y -= 2,
        // scale=0.6, noGravity=true. Screen coordinates use +Y downward.
        float vx = RollRange(-20, 21) * 0.1f;
        float vy = RollRange(-20, 21) * 0.1f;
        vx *= 0.5f;
        vy = vy * 0.5f + 1f;
        vx = vx * 0.1f - rainVelocityPx.X * 0.025f;
        vy = vy * 0.1f - rainVelocityPx.Y * 0.025f - 2f;
        splash.ScreenPosition = dustScreenPosition;
        splash.VelocityPx = new Vector2(vx, vy);
        splash.Scale = 0.6f;
        splash.Alpha = 38f;
        splash.Active = true;
        splash.Node.MaterialOverride = GetRainSplashMaterial(dustType, sub);
        RenderRainSplashVisual(splash, screenSize);
        LastRainSplashDustType = dustType;
        LastRainSplashInitialScale = splash.Scale;
        LastRainSplashInitialAlpha = splash.Alpha;
        LastRainSplashVelocityPx = splash.VelocityPx;
        LastRainSplashScreenPosition = dustScreenPosition;
        LastRainSplashWorldPosition = dustWorld;
        RainSplashSpawnCount++;
    }

    /// <summary>Projects the logical 2D dust screen position/scale onto the camera
    /// weather plane. Vanilla dust is an 8x8 px sprite drawn at its top-left screen
    /// position; the billboard center sits 4 px right/down on the same plane.</summary>
    private void RenderRainSplashVisual(RainSplashParticle splash, Vector2 screenSize)
    {
        var camera = GetRainCamera();
        if (camera == null)
        {
            splash.Node.Visible = false;
            return;
        }
        Vector2 centerScreen = splash.ScreenPosition + new Vector2(4f, 4f);
        if (!TryProjectRainScreenPoint(centerScreen, screenSize, out Vector3 centerWorld))
        {
            splash.Node.Visible = false;
            return;
        }
        float halfH = WeatherOverlay.WeatherProjectionDepth *
            Mathf.Tan(Mathf.DegToRad(camera.Fov) * 0.5f);
        float worldPerPixel = 2f * halfH / Mathf.Max(1f, screenSize.Y);
        splash.Node.GlobalPosition = centerWorld;
        splash.Node.Scale = Vector3.One * (8f * splash.Scale * worldPerPixel);
        splash.Node.Transparency = Mathf.Clamp(splash.Alpha / 255f, 0f, 1f);
        splash.Node.Visible = true;
    }

    private void UpdateRainSplashes(float dt)
    {
        float ticks = Mathf.Max(0f, dt * 60f);
        if (ticks <= 0f) return;
        Vector2 screenSize = GetRainScreenPlaneSize();
        foreach (var splash in _rainSplashes)
        {
            if (!splash.Active) continue;
            // Vanilla Dust.Update order: position += velocity in screen pixels;
            // water-type branch (alpha +2, scale -0.005, alpha>255 => scale=0,
            // Y clamp<=4, noGravity scale +0.03 / vx *=1.05 / vy +=0.15); non-304
            // vx*=0.99; generic fadeIn=0 scale -0.01; final noGravity velocity*=0.92,
            // scale -0.04. Logical update stays on the 2D weather plane; rendering is
            // re-projected through the same camera plane every frame.
            splash.ScreenPosition += splash.VelocityPx * ticks;
            splash.Alpha += 2f * ticks;
            splash.Scale -= 0.005f * ticks;
            if (splash.Alpha > 255f) splash.Scale = 0f;
            if (splash.VelocityPx.Y > 4f) splash.VelocityPx.Y = 4f;
            splash.Scale += 0.03f * ticks;
            splash.VelocityPx.X *= Mathf.Pow(1.05f, ticks);
            splash.VelocityPx.Y += 0.15f * ticks;
            splash.VelocityPx.X *= Mathf.Pow(0.99f, ticks);
            splash.Scale -= 0.01f * ticks;
            splash.VelocityPx *= Mathf.Pow(0.92f, ticks);
            splash.Scale -= 0.04f * ticks;
            if (splash.Scale <= 0f || splash.Alpha >= 255f)
            {
                splash.Active = false;
                splash.Node.Visible = false;
                continue;
            }
            RenderRainSplashVisual(splash, screenSize);
        }
    }

    public Vector2 FirstActiveRainSplashScreenPositionForTest
    {
        get
        {
            foreach (var splash in _rainSplashes)
                if (splash.Active) return splash.ScreenPosition;
            return Vector2.Zero;
        }
    }

    public Vector2 FirstActiveRainSplashVelocityForTest
    {
        get
        {
            foreach (var splash in _rainSplashes)
                if (splash.Active) return splash.VelocityPx;
            return Vector2.Zero;
        }
    }

    public Vector3 FirstActiveRainSplashNodeWorldPositionForTest
    {
        get
        {
            foreach (var splash in _rainSplashes)
                if (splash.Active) return splash.Node.GlobalPosition;
            return Vector3.Zero;
        }
    }

    /// <summary>
    /// Vanilla SceneMetrics zone scan exact dimensions: copies the 169x124 ZoneScanSize
    /// rectangle on the player's local Z slice (the 3D equivalent of Terraria's side-view
    /// tile plane) and tallies SceneMetrics-affiliated Snow/Ice and Desert sand tiles.
    /// </summary>
    /// <summary>Vanilla SceneMetrics.ZoneScanSize (169x124 tiles) mapped to the player's local Z slice.</summary>
    public const int SceneMetricsScanWidth = 169;
    public const int SceneMetricsScanHeight = 124;
    /// <summary>3D sampling slab depth across local Z (±1 voxel around the player).
    /// Each 2D sample column resolves to the nearest non-empty Z slice (center first,
    /// then -Z, then +Z), preserving vanilla 169x124 tile-count thresholds while
    /// accounting for blocks slightly in front/behind the player plane.</summary>
    public const int SceneMetricsScanDepth = 3;
    public const int SceneMetricsSampleRadiusXZ = 16;
    public const int SceneMetricsSampleRadiusY = 9;
    public Vector3I SceneMetricsSampleDimensionsForTest =>
        new(SceneMetricsScanWidth, SceneMetricsScanHeight, SceneMetricsScanDepth);
    public static int ResolveNearestSliceModel(int centerModel, int minusModel,
        int plusModel) =>
        centerModel != 0 ? centerModel : minusModel != 0 ? minusModel : plusModel;
    public int ResolveNearestSliceModelForTest(int centerModel, int minusModel,
        int plusModel) => ResolveNearestSliceModel(centerModel, minusModel, plusModel);
    public Vector2I VanillaZoneScanSizeForTest => new(SceneMetricsScanWidth, SceneMetricsScanHeight);
    public int SceneMetricsSampleRadiusXZForTest => SceneMetricsSampleRadiusXZ;
    public int SceneMetricsSampleRadiusYForTest => SceneMetricsSampleRadiusY;

    private void ScanSceneTileMetrics(Node3D player)
    {
        _playerSnowTileCount = 0;
        _playerDesertSandTileCount = 0;
        _playerRawSandTileCount = 0;
        _playerOceanSandTileCount = 0;
        _playerSandstormYellowTileCount = 0;
        _playerSandstormPurpleTileCount = 0;
        _playerSandstormCrimsonTileCount = 0;
        _playerSandstormHallowTileCount = 0;
        _playerEvilTileCount = 0;
        _playerBloodTileCount = 0;
        _playerHolyTileCount = 0;
        _playerHoneyBlockCount = 0;
        _rawEvilTileCount = 0;
        _rawBloodTileCount = 0;
        _rawHolyTileCount = 0;
        _rawHoneyTileCount = 0;
        _rawJungleTileCount = 0;
        _rawMushroomTileCount = 0;
        _rawGraveyardTileCount = 0;
        _rawSunflowerTileCount = 0;
        _rawDungeonTileCount = 0;
        _playerShimmerTileCount = 0;
        _playerDungeonTileCount = 0;
        _sceneMetricsPlayerInOceanDepth = false;
        _sceneMetricsPlayerHasDungeonWall = false;
        _sceneMetricsPlayerRow = float.NaN;
        _activeMonolithType = -1;
        _bloodMoonMonolith = false;
        _sceneShimmerMonolithState = 0;
        _crtMonolith = false;
        _retroMonolith = false;
        _noirMonolith = false;
        _radioThingMonolith = false;
        _echoMonolithActive = false;
        _partyMonolithCount = 0;
        _rainSnowCoverage = 0f;
        var terrain = MainScene?.Terrain;
        if (terrain == null || player == null || !GodotObject.IsInstanceValid(player)) return;
        Vector3 local = terrain.ToLocal(player.GlobalPosition);
        var center = new Vector3I(
            Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
        var size = new Vector3I(SceneMetricsScanWidth, SceneMetricsScanHeight,
            SceneMetricsScanDepth);
        var origin = center - new Vector3I(SceneMetricsScanWidth / 2,
            SceneMetricsScanHeight / 2, SceneMetricsScanDepth / 2);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        tool.Copy(origin, buffer, 1, withMetadata: false);
        using var projected = new VoxelBuffer();
        projected.Create(SceneMetricsScanWidth, SceneMetricsScanHeight, 1);
        ProjectNearestSlice(buffer, projected);
        var counts = BiomeDetector.CountZoneBlocks(projected);
        _playerSnowTileCount = counts.GetValueOrDefault("Snow", 0);
        _playerRawSandTileCount = counts.GetValueOrDefault("Desert", 0);
        _playerOceanSandTileCount = CountOceanSandTiles(projected,
            new Vector3I(origin.X, origin.Y, center.Z));
        // Vanilla SceneMetrics.AggregateTileCounts:
        // DesertSandTileCount = Math.Max(0, SandTileCount - OceanSandTileCount).
        _playerDesertSandTileCount = Math.Max(0,
            _playerRawSandTileCount - _playerOceanSandTileCount);
        CountSandstormPaletteTiles(projected);
        int evil = _rawEvilTileCount;
        int blood = _rawBloodTileCount;
        int holy = _rawHolyTileCount;
        NormalizeSceneMetricCounts(ref evil, ref blood, ref holy);
        _playerEvilTileCount = evil;
        _playerBloodTileCount = blood;
        _playerHolyTileCount = holy;
        _playerHoneyBlockCount = _rawHoneyTileCount;
        _playerJungleTileCount = _rawJungleTileCount;
        _playerMushroomTileCount = _rawMushroomTileCount;
        _playerGraveyardTileCount = Math.Max(0,
            _rawGraveyardTileCount - _rawSunflowerTileCount / 2);
        _playerSunflowerTileCount = _rawSunflowerTileCount;
        _playerDungeonTileCount = _rawDungeonTileCount;
        var scanPlayerCell = new Vector3I(
            Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y),
            Mathf.FloorToInt(local.Z));
        _sceneMetricsPlayerInOceanDepth = IsOceanDepthVoxel(
            scanPlayerCell.X, scanPlayerCell.Y, scanPlayerCell.Z);
        _sceneMetricsPlayerRow = WorldRowAtLocalY(local.Y);
        _sceneMetricsPlayerHasDungeonWall = HasDungeonWallAtCell(scanPlayerCell);
        _playerShimmerTileCount = CountShimmerTilesInSceneBox(scanPlayerCell);
        ScanActiveSceneMonoliths(local);
        // Vanilla SceneMetrics.BehindBackwall = tile.wall > 0 at the player tile.
        // 3D mapping: any background wall face adjacent to the player's voxel cell.
        _playerBehindBackwall = false;
        if (MainScene?.Walls is { } walls)
        {
            var cell = new Vector3I(
                Mathf.FloorToInt(local.X), Mathf.FloorToInt(local.Y), Mathf.FloorToInt(local.Z));
            foreach (Vector3I normal in WallFaceNormals)
            {
                if (!string.IsNullOrEmpty(walls.GetWallId(cell - normal, normal)))
                {
                    _playerBehindBackwall = true;
                    break;
                }
            }
        }
        // Vanilla Rain.NewRain: clamp(SnowTileCount / SceneMetrics.SnowTileThreshold).
        _rainSnowCoverage = Mathf.Clamp(
            _playerSnowTileCount / (float)SnowTileThreshold, 0f, 1f);
    }

    private static sbyte[] _sandstormPaletteGroupByModel = new sbyte[4096];
    private static byte[] _sandstormPaletteGroupKnown = new byte[4096];

    private static sbyte SandstormPaletteGroupForModel(int modelIndex)
    {
        if (modelIndex <= 0) return -1;
        if ((uint)modelIndex >= (uint)_sandstormPaletteGroupByModel.Length)
        {
            int next = Math.Max(_sandstormPaletteGroupByModel.Length, 4096);
            while (next <= modelIndex) next *= 2;
            Array.Resize(ref _sandstormPaletteGroupByModel, next);
            Array.Resize(ref _sandstormPaletteGroupKnown, next);
        }
        if (_sandstormPaletteGroupKnown[modelIndex] == 0)
        {
            string blockId = Blocks.Id(modelIndex);
            sbyte group = blockId switch
            {
                // TileID 53 Sand / 396 Sandstone / 397 HardenedSand.
                "Sand" or "Sandstone" or "HardenedSand" => 0,
                // TileID 112 Ebonsand / 400 CorruptSandstone / 398 CorruptHardenedSand.
                "EbonsandBlock" or "CorruptSandstone" or "CorruptHardenedSand" => 1,
                // TileID 234 Crimsand / 401 CrimsonSandstone / 399 CrimsonHardenedSand.
                "CrimsandBlock" or "CrimsonSandstone" or "CrimsonHardenedSand" => 2,
                // TileID 116 Pearlsand / 403 HallowSandstone / 402 HallowHardenedSand.
                "Pearlsand" or "HallowSandstone" or "HallowHardenedSand" => 3,
                _ => -1,
            };
            _sandstormPaletteGroupByModel[modelIndex] = group;
            _sandstormPaletteGroupKnown[modelIndex] = 1;
        }
        return _sandstormPaletteGroupByModel[modelIndex];
    }

    private static sbyte[] _sceneMetricClassByModel = new sbyte[4096];
    private static int[] _sceneMetricTileIdByModel = new int[4096];
    private static byte[] _sceneMetricClassKnown = new byte[4096];

    /// <summary>Vanilla SceneMetrics.AggregateTileCounts tile lists mapped to BlockPalette TileID:
    /// bit 0 Honey (229), bit 1 Holy (109/492/110/113/117/116/164/403/402),
    /// bit 2 Evil (23/661/24/25/32/112/163/400/398/474),
    /// bit 3 Blood (199/662/201/203/200/401/399/234/352/195).</summary>
    private static sbyte SceneMetricClassForModel(int modelIndex)
    {
        if (modelIndex <= 0) return 0;
        if ((uint)modelIndex >= (uint)_sceneMetricClassByModel.Length)
        {
            int next = Math.Max(_sceneMetricClassByModel.Length, 4096);
            while (next <= modelIndex) next *= 2;
            Array.Resize(ref _sceneMetricClassByModel, next);
            Array.Resize(ref _sceneMetricTileIdByModel, next);
            Array.Resize(ref _sceneMetricClassKnown, next);
        }
        if (_sceneMetricClassKnown[modelIndex] == 0)
        {
            int tileId = Blocks.TileId(Blocks.Id(modelIndex));
            _sceneMetricTileIdByModel[modelIndex] = tileId;
            sbyte flags = 0;
            switch (tileId)
            {
                case 229:
                    flags |= 1;
                    break;
                case 109:
                case 492:
                case 110:
                case 113:
                case 117:
                case 116:
                case 164:
                case 403:
                case 402:
                    flags |= 2;
                    break;
                case 23:
                case 661:
                case 24:
                case 25:
                case 32:
                case 112:
                case 163:
                case 400:
                case 398:
                case 474:
                    flags |= 4;
                    break;
                case 199:
                case 662:
                case 201:
                case 203:
                case 200:
                case 401:
                case 399:
                case 234:
                case 352:
                case 195:
                    flags |= 8;
                    break;
            }
            _sceneMetricClassByModel[modelIndex] = flags;
            _sceneMetricClassKnown[modelIndex] = 1;
        }
        return _sceneMetricClassByModel[modelIndex];
    }

    private void TallySceneMetricModel(int modelIndex)
    {
        sbyte flags = SceneMetricClassForModel(modelIndex);
        if ((flags & 1) != 0) _rawHoneyTileCount++;
        if ((flags & 2) != 0) _rawHolyTileCount++;
        if ((flags & 4) != 0) _rawEvilTileCount++;
        if ((flags & 8) != 0) _rawBloodTileCount++;
        if (modelIndex <= 0 || modelIndex >= _sceneMetricTileIdByModel.Length) return;
        int tileId = _sceneMetricTileIdByModel[modelIndex];
        // Vanilla SceneMetrics.AggregateTileCounts exact tile lists:
        // Jungle 60/61/62/74/225 (+226 non-remix); Mushroom 70/71/72/528;
        // Graveyard tombstone 85 minus half Sunflower(27); Sunflower tracked too.
        switch (tileId)
        {
            case 60:
            case 61:
            case 62:
            case 74:
            case 225:
                _rawJungleTileCount++;
                break;
            case 226:
                if (!WorldPlan.RemixTerrainActive) _rawJungleTileCount++;
                break;
            case 70:
            case 71:
            case 72:
            case 528:
                _rawMushroomTileCount++;
                break;
            case 85:
                _rawGraveyardTileCount++;
                break;
            case 27:
                _rawSunflowerTileCount++;
                break;
            case 41:
            case 43:
            case 44:
            case 481:
            case 482:
            case 483:
                _rawDungeonTileCount++;
                break;
        }
    }

    private bool HasDungeonWallAtCell(Vector3I cell)
    {
        var walls = MainScene?.Walls;
        if (walls == null) return false;
        foreach (Vector3I normal in WallFaceNormals)
        {
            string wallId = walls.GetWallId(cell - normal, normal);
            if (string.IsNullOrEmpty(wallId)) continue;
            if (WallCatalog.TryGetWallId(wallId, out int wallType) &&
                WallSystem.IsDungeonWallType(wallType))
                return true;
        }
        return false;
    }

    /// <summary>
    /// Vanilla SceneMetrics.ScanOnScreenTiles monolith detection (tiles 410/480/509/
    /// 657/658/720/721/725/733 etc.). Generic placed monolith models in this project
    /// have no off/on mesh or wiring toggle, so activation is stored as Node metadata
    /// "monolith_active" (default inactive) and scanned within the same 169x124x+/-1
    /// local scan window as ActiveFountainColor. EchoMonolith uses its existing
    /// EchoMonolithActive state. Non-weather monolith filters are not rendered here.
    /// </summary>
    private void ScanActiveSceneMonoliths(Vector3 playerLocal)
    {
        var tree = GetTree();
        var main = MainScene;
        if (tree == null || main?.Terrain == null) return;
        foreach (Node node in tree.GetNodesInGroup("placed_furniture"))
        {
            if (node is not PlacedHouseItem item || !GodotObject.IsInstanceValid(item) ||
                item.IsQueuedForDeletion() || item.GetParent() != main) continue;
            string id = item.FurnitureId;
            if (!IsMonolithSceneId(id)) continue;
            Vector3 itemLocal = main.Terrain.ToLocal(item.GlobalPosition);
            if (Mathf.Abs(itemLocal.X - playerLocal.X) > 84.5f ||
                Mathf.Abs(itemLocal.Y - playerLocal.Y) > 62.5f ||
                Mathf.Abs(itemLocal.Z - playerLocal.Z) > 1f) continue;
            bool active = id == "EchoMonolith"
                ? item.EchoMonolithActive
                : item.MonolithActive;
            if (!active)
            {
                if (id == "ShimmerMonolith") _sceneShimmerMonolithState = 0;
                continue;
            }
            switch (id)
            {
                case "VortexMonolith": _activeMonolithType = 0; break;
                case "NebulaMonolith": _activeMonolithType = 1; break;
                case "StardustMonolith": _activeMonolithType = 2; break;
                case "SolarMonolith": _activeMonolithType = 3; break;
                case "VoidMonolith": _activeMonolithType = 4; break;
                case "BloodMoonMonolith": _bloodMoonMonolith = true; break;
                case "ShimmerMonolith": _sceneShimmerMonolithState = 1; break;
                case "CRTMonolith": _crtMonolith = true; break;
                case "RetroMonolith": _retroMonolith = true; break;
                case "NoirMonolith": _noirMonolith = true; break;
                case "RadioThingMonolith": _radioThingMonolith = true; break;
                case "EchoMonolith": _echoMonolithActive = true; break;
                case "PartyMonolith": _partyMonolithCount++; break;
            }
        }
    }

    private static bool IsMonolithSceneId(string id) => id is
        "VortexMonolith" or "NebulaMonolith" or "StardustMonolith" or "SolarMonolith" or
        "VoidMonolith" or "BloodMoonMonolith" or "ShimmerMonolith" or "CRTMonolith" or
        "RetroMonolith" or "NoirMonolith" or "RadioThingMonolith" or "PartyMonolith" or
        "EchoMonolith";

    /// <summary>Test helper: spawn a real PlacedHouseItem monolith fixture at local pos.</summary>
    public Node? SpawnMonolithForTest(string furnitureId, Vector3 localPos, bool active)
    {
        var main = MainScene;
        if (main?.Terrain == null) return null;
        var cell = new Vector3I(Mathf.FloorToInt(localPos.X),
            Mathf.FloorToInt(localPos.Y), Mathf.FloorToInt(localPos.Z));
        var item = new PlacedHouseItem
        {
            FurnitureId = furnitureId,
            VoxelPos = cell,
            Position = main.Terrain.ToGlobal(localPos),
        };
        main.AddChild(item);
        item.SetMonolithActive(active);
        return item;
    }

    /// <summary>
    /// Vanilla SceneMetrics counts Shimmer liquid tiles (liquid type 3) in the 169x124
    /// zone scan. In the 3D world shimmer lives in FluidSystem static volumes and
    /// simulation cells rather than 2D tiles, so this 3D mapping counts fluid cells
    /// overlapping the scan X/Y rectangle (169x124) and a +/-62 cell Z band around the
    /// player; each 3D fluid cell counts as one tile. This is an explicit irreconcilable
    /// 3D mapping (there is no flat per-tile liquid array in a voxel world).
    /// </summary>
    private int CountShimmerTilesInSceneBox(Vector3I center)
    {
        var fluids = MainScene?.FluidSystem;
        var terrain = MainScene?.Terrain;
        if (fluids == null || terrain == null) return 0;
        int halfX = SceneMetricsScanWidth / 2;
        int halfY = SceneMetricsScanHeight / 2;
        int halfZ = SceneMetricsScanHeight / 2;
        int minX = center.X - halfX, maxX = center.X + halfX;
        int minY = center.Y - halfY, maxY = center.Y + halfY;
        int minZ = center.Z - halfZ, maxZ = center.Z + halfZ;
        int count = 0;
        foreach (var volume in fluids.Volumes)
        {
            if (volume.Type != FluidType.Shimmer) continue;
            Aabb bounds = volume.Bounds;
            Vector3 localMin = new(float.PositiveInfinity, float.PositiveInfinity,
                float.PositiveInfinity);
            Vector3 localMax = new(float.NegativeInfinity, float.NegativeInfinity,
                float.NegativeInfinity);
            for (int ix = 0; ix <= 1; ix++)
                for (int iy = 0; iy <= 1; iy++)
                    for (int iz = 0; iz <= 1; iz++)
                    {
                        Vector3 worldCorner = bounds.Position + new Vector3(
                            ix == 0 ? 0f : bounds.Size.X,
                            iy == 0 ? 0f : bounds.Size.Y,
                            iz == 0 ? 0f : bounds.Size.Z);
                        Vector3 localCorner = terrain.ToLocal(worldCorner);
                        localMin = localMin.Min(localCorner);
                        localMax = localMax.Max(localCorner);
                    }
            int x0 = Mathf.Max(minX, Mathf.FloorToInt(localMin.X));
            int x1 = Mathf.Min(maxX, Mathf.CeilToInt(localMax.X) - 1);
            int y0 = Mathf.Max(minY, Mathf.FloorToInt(localMin.Y));
            int y1 = Mathf.Min(maxY, Mathf.CeilToInt(localMax.Y) - 1);
            int z0 = Mathf.Max(minZ, Mathf.FloorToInt(localMin.Z));
            int z1 = Mathf.Min(maxZ, Mathf.CeilToInt(localMax.Z) - 1);
            if (x1 >= x0 && y1 >= y0 && z1 >= z0)
                count += (x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1);
        }
        foreach (var (cell, type, level) in fluids.ExportSimulationCells())
        {
            if (type != (int)FluidType.Shimmer || level <= 0) continue;
            if (cell.X < minX || cell.X > maxX || cell.Y < minY || cell.Y > maxY ||
                cell.Z < minZ || cell.Z > maxZ) continue;
            count++;
        }
        return count;
    }

    private void TallySandstormPaletteModel(int modelIndex)
    {
        TallySceneMetricModel(modelIndex);
        switch (SandstormPaletteGroupForModel(modelIndex))
        {
            case 0: _playerSandstormYellowTileCount++; break;
            case 1: _playerSandstormPurpleTileCount++; break;
            case 2: _playerSandstormCrimsonTileCount++; break;
            case 3: _playerSandstormHallowTileCount++; break;
        }
    }

    private void CountSandstormPaletteTiles(VoxelBuffer buffer)
    {
        var size = buffer.GetSize();
        int total = size.X * size.Y * size.Z;
        if (total <= 0) return;
        const VoxelBuffer.ChannelId channelId = VoxelBuffer.ChannelId.ChannelType;
        var depth = buffer.GetChannelDepth((uint)channelId);
        if (depth == VoxelBuffer.Depth.Depth16Bit)
        {
            byte[] raw = buffer.GetChannelAsByteArray(channelId);
            if (raw.Length >= total * 2)
            {
                ReadOnlySpan<ushort> models = MemoryMarshal.Cast<byte, ushort>(raw.AsSpan(0, total * 2));
                for (int i = 0; i < models.Length; i++)
                    TallySandstormPaletteModel(models[i]);
                return;
            }
        }
        else if (depth == VoxelBuffer.Depth.Depth8Bit)
        {
            byte[] raw = buffer.GetChannelAsByteArray(channelId);
            int n = Math.Min(raw.Length, total);
            for (int i = 0; i < n; i++)
                TallySandstormPaletteModel(raw[i]);
            return;
        }
        uint channel = (uint)channelId;
        for (int z = 0; z < size.Z; ++z)
            for (int y = 0; y < size.Y; ++y)
                for (int x = 0; x < size.X; ++x)
                    TallySandstormPaletteModel((int)buffer.GetVoxel(x, y, z, channel));
    }

    /// <summary>Collapses a 3D scan slab (W x H x 3, local Z index 0=-1, 1=0,
    /// 2=+1 around the player) into a 2D tile plane by taking the nearest non-empty
    /// Z slice per column: center first, then -Z, then +Z.</summary>
    private static void ProjectNearestSlice(VoxelBuffer slab, VoxelBuffer projected)
    {
        Vector3I size = slab.GetSize();
        int w = size.X, h = size.Y, d = size.Z;
        if (w <= 0 || h <= 0 || d <= 0) return;
        const VoxelBuffer.ChannelId channelId = VoxelBuffer.ChannelId.ChannelType;
        uint channel = (uint)channelId;
        int plane = w * h;
        int total = plane * d;
        var depth = slab.GetChannelDepth(channel);
        if (depth == VoxelBuffer.Depth.Depth16Bit)
        {
            byte[] raw = slab.GetChannelAsByteArray(channelId);
            if (raw.Length >= total * 2)
            {
                ReadOnlySpan<ushort> models = MemoryMarshal.Cast<byte, ushort>(
                    raw.AsSpan(0, total * 2));
                int centerBase = plane;
                int minusBase = 0;
                int plusBase = plane * 2;
                for (int i = 0; i < plane; i++)
                {
                    int model = ResolveNearestSliceModel(
                        models[centerBase + i], models[minusBase + i],
                        models[plusBase + i]);
                    if (model == 0) continue;
                    int x = i % w;
                    int y = i / w;
                    projected.SetVoxel((ulong)model, x, y, 0, channel);
                }
                return;
            }
        }
        else if (depth == VoxelBuffer.Depth.Depth8Bit)
        {
            byte[] raw = slab.GetChannelAsByteArray(channelId);
            int n = Math.Min(raw.Length, total);
            if (n >= total)
            {
                int centerBase = plane;
                int minusBase = 0;
                int plusBase = plane * 2;
                for (int i = 0; i < plane; i++)
                {
                    int model = ResolveNearestSliceModel(raw[centerBase + i],
                        raw[minusBase + i], raw[plusBase + i]);
                    if (model == 0) continue;
                    int x = i % w;
                    int y = i / w;
                    projected.SetVoxel((ulong)model, x, y, 0, channel);
                }
                return;
            }
        }
        int centerZ = d / 2;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int centerModel = (int)slab.GetVoxel(x, y, centerZ, channel);
                int minusModel = centerZ > 0
                    ? (int)slab.GetVoxel(x, y, centerZ - 1, channel) : 0;
                int plusModel = centerZ + 1 < d
                    ? (int)slab.GetVoxel(x, y, centerZ + 1, channel) : 0;
                int model = ResolveNearestSliceModel(centerModel, minusModel, plusModel);
                if (model != 0)
                    projected.SetVoxel((ulong)model, x, y, 0, channel);
            }
    }

    /// <summary>Vanilla GenVars oceanLevel = (worldSurface + rockLayer)/2 + 40 maps to
    /// vanilla row units; WorldPlan ocean side bands map vanilla beachDistance=380
    /// edge strips to the 3D X bands used by BiomeDetector ocean classification.</summary>
    public bool IsOceanSandVoxelForTest(int vx, int vy, int vz) =>
        IsOceanDepthVoxel(vx, vy, vz);

    private bool IsOceanDepthVoxel(int vx, int vy, int vz)
    {
        if (!WorldPlan.IsInOceanBandVoxelX(vx)) return false;
        int surface = BiomeDetector.GetPlayableSurfaceHeight(vx, vz);
        int rockDepth = WorldFeatures.GetRockLayerDepth(vx, vz);
        float rockLayerRow = WorldRowAtLocalY(surface - rockDepth);
        float oceanLevelRow = (GlobalWorldSurfaceRow + rockLayerRow) * 0.5f + 40f;
        return WorldRowAtLocalY(vy) <= oceanLevelRow;
    }

    private int CountOceanSandTiles(VoxelBuffer buffer, Vector3I origin)
    {
        Vector3I size = buffer.GetSize();
        int total = size.X * size.Y * size.Z;
        if (total <= 0) return 0;
        bool overlapsOceanBand = false;
        for (int x = 0; x < size.X; x++)
        {
            if (WorldPlan.IsInOceanBandVoxelX(origin.X + x))
            {
                overlapsOceanBand = true;
                break;
            }
        }
        if (!overlapsOceanBand) return 0;
        int count = 0;
        void CheckCell(int index, int model)
        {
            if (model <= 0) return;
            // TileID groups 53/396/397/112/400/398/234/401/399/116/403/402 =
            // vanilla TileID.Sets.isDesertBiomeSand (SandTileCount).
            if (SandstormPaletteGroupForModel(model) < 0) return;
            int plane = size.X * size.Y;
            int z = index / plane;
            int rem = index % plane;
            int y = rem / size.X;
            int x = rem % size.X;
            if (IsOceanDepthVoxel(origin.X + x, origin.Y + y, origin.Z + z))
                count++;
        }
        const VoxelBuffer.ChannelId channelId = VoxelBuffer.ChannelId.ChannelType;
        var depth = buffer.GetChannelDepth((uint)channelId);
        if (depth == VoxelBuffer.Depth.Depth16Bit)
        {
            byte[] raw = buffer.GetChannelAsByteArray(channelId);
            if (raw.Length >= total * 2)
            {
                ReadOnlySpan<ushort> models = MemoryMarshal.Cast<byte, ushort>(
                    raw.AsSpan(0, total * 2));
                for (int i = 0; i < models.Length; i++) CheckCell(i, models[i]);
                return count;
            }
        }
        else if (depth == VoxelBuffer.Depth.Depth8Bit)
        {
            byte[] raw = buffer.GetChannelAsByteArray(channelId);
            int n = Math.Min(raw.Length, total);
            for (int i = 0; i < n; i++) CheckCell(i, raw[i]);
            return count;
        }
        uint channel = (uint)channelId;
        for (int z = 0; z < size.Z; z++)
            for (int y = 0; y < size.Y; y++)
                for (int x = 0; x < size.X; x++)
                {
                    int model = (int)buffer.GetVoxel(x, y, z, channel);
                    if (model <= 0 || SandstormPaletteGroupForModel(model) < 0) continue;
                    if (IsOceanDepthVoxel(origin.X + x, origin.Y + y, origin.Z + z))
                        count++;
                }
        return count;
    }

    /// <summary>
    /// Vanilla Rain.cs adaptation: drop count scales with cloudAlpha and
    /// (1 - snowCoverage^2) (Rain.NewRain), fall vector (windSpeedCurrent * 18, 14)
    /// per tick -> slanted 3D streaks around the player. Drops collide with the terrain
    /// surface column and emit Dust water splashes.
    /// </summary>
    /// <summary>Vanilla Rain.GetRainFallVelocity: (windSpeedCurrent * 18, 14) px/tick.</summary>
    public Vector2 RainFallVelocityPxPerTick => new(WindSpeedCurrent * 18f, 14f);
    public float RainFallSpeedWorldPerSecond =>
        14f * PlayerMovementRules.PxPerTickToWorldPerSec;
    public float RainSpawnAttemptsPerTickForTest { get; private set; }

    public string RainDropTexturePathForTest(int index)
    {
        if (index < 0 || index >= RainDropPoolSize || !_rainDropUsesAtlas) return string.Empty;
        return _rainDropTexturePath;
    }

    public Vector2 RainDropUvScaleForTest(int index)
    {
        if (index < 0 || index >= RainDropPoolSize || !_rainDropUsesAtlas) return Vector2.Zero;
        return new Vector2(2f / 168f, 40f / 42f);
    }

    public Vector2 RainDropUvOffsetForTest(int index)
    {
        if (index < 0 || index >= RainDropPoolSize || !_rainDropUsesAtlas) return Vector2.Zero;
        int type = Mathf.Clamp(_rainDropType[index], 0, 41);
        return new Vector2(type * 4f / 168f, 0f);
    }

    public bool RainDropMultiMeshActiveForTest =>
        _rainDropMultiMesh != null && _rainDropMesh != null && _rainDropMesh.Visible;
    public MultiMeshInstance3D? RainDropMultiMeshForTest => _rainDropMesh;
    /// <summary>Test-only hard clear of active rain drops (vanilla StopRain/ClearRain
    /// does not trim existing Rain.Update drops).</summary>
    public void ClearRainDropsForTest()
    {
        for (int i = 0; i < RainDropPoolSize; i++) _rainDropVisible[i] = false;
        if (_rainDropMultiMesh != null) _rainDropMultiMesh.VisibleInstanceCount = 0;
    }

    /// <summary>Vanilla world tile row coordinate (top=0, increasing downward).
    /// The 3D bounded vertical span [MinWorldY, SkyCeilingY] is linearly mapped
    /// onto vanilla maxTilesY rows for the selected world size, so weather row
    /// constants (worldSurface, rock layer, bottom 320-row band) keep vanilla
    /// row units instead of treating one voxel as one 2D tile row.</summary>
    public float WorldRowAtLocalY(float localY) =>
        WeatherPlaneMapping.WorldRowAtLocalY(localY);
    public float LocalYAtWorldRow(float row) =>
        WeatherPlaneMapping.LocalYAtWorldRow(row);

    /// <summary>Vanilla Main.UpdateAtmosphereTransparencyToSkyColor formula:
    /// atmo = clamp((tileRow - (65 + 10*num)) / (worldSurface/5), 0, 1),
    /// num = (maxTilesX/4200)^2.</summary>
    private static float AtmosphereTransparencyForRows(float tileRow, float worldSurfaceRow)
    {
        float num = VanillaAtmoNum();
        float denominator = Mathf.Max(0.001f, worldSurfaceRow / 5f);
        return Mathf.Clamp((tileRow - (65f + 10f * num)) / denominator, 0f, 1f);
    }
    public float ComputeAtmosphereTransparencyForRowsForTest(float tileRow, float worldSurfaceRow) =>
        AtmosphereTransparencyForRows(tileRow, worldSurfaceRow);
    /// <summary>Vanilla TerrainPass worldSurface: max column surface row + 25 tiles.
    /// Sampled once from the 3D terrain height field and shared by rain atmo,
    /// background lightning and thunder cue clamping.</summary>
    public float GlobalWorldSurfaceRow
    {
        get
        {
            if (!float.IsNaN(_globalWorldSurfaceRow)) return _globalWorldSurfaceRow;
            float halfX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : WorldPlan.MacroHalfX * 3f;
            float halfZ = WorldPlan.IsBounded ? WorldPlan.BoundHalfZ : WorldPlan.MacroHalfZ * 3f;
            float maxSurfaceRow = 1f;
            const float step = 12f;
            for (float x = -halfX; x <= halfX + 0.001f; x += step)
            {
                for (float z = -halfZ; z <= halfZ + 0.001f; z += step)
                {
                    int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
                    float row = WorldRowAtLocalY(surface);
                    if (row > maxSurfaceRow) maxSurfaceRow = row;
                }
            }
            _globalWorldSurfaceRow = maxSurfaceRow + 25f;
            return _globalWorldSurfaceRow;
        }
    }
    public float GlobalWorldSurfaceRowForTest => GlobalWorldSurfaceRow;
    private float _globalWorldRockRow = float.NaN;
    public float GlobalWorldRockRow
    {
        get
        {
            if (!float.IsNaN(_globalWorldRockRow)) return _globalWorldRockRow;
            float halfX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX : WorldPlan.MacroHalfX * 3f;
            float halfZ = WorldPlan.IsBounded ? WorldPlan.BoundHalfZ : WorldPlan.MacroHalfZ * 3f;
            float maxRockRow = 1f;
            const float step = 12f;
            for (float x = -halfX; x <= halfX + 0.001f; x += step)
            {
                for (float z = -halfZ; z <= halfZ + 0.001f; z += step)
                {
                    int surface = BiomeDetector.GetPlayableSurfaceHeight(x, z);
                    int rockDepth = WorldFeatures.GetRockLayerDepth(Mathf.FloorToInt(x), Mathf.FloorToInt(z));
                    float row = WorldRowAtLocalY(surface - rockDepth);
                    if (row > maxRockRow) maxRockRow = row;
                }
            }
            _globalWorldRockRow = maxRockRow;
            return _globalWorldRockRow;
        }
    }
    public float GlobalWorldRockRowForTest => GlobalWorldRockRow;
    public float WorldRowAtLocalYForTest(float localY) => WorldRowAtLocalY(localY);
    public float VanillaTileXAtLocalXForTest(float localX) =>
        WeatherPlaneMapping.VanillaTileXAtLocalX(localX);
    public int VanillaMaxTilesXForTest => WeatherPlaneMapping.VanillaMaxTilesX();
    public int WaveQualityForTest => GameSettings.WaveQuality;
    public void SetWaveQualityForTest(int quality)
    {
        GameSettings.WaveQuality = Mathf.Clamp(quality, 0, 3);
    }
    /// <summary>Vanilla SceneState WaterDistortion active gate: Main.WaveQuality > 0.</summary>
    public bool SceneStateWaterDistortionActive => GameSettings.WaveQuality > 0;
    /// <summary>Vanilla SceneState.Update WaterDistortion intensity formula, mapped with
    /// player tile X/Y and shared maxTilesX/maxTilesY row scale.</summary>
    public float SceneStateWaterDistortionIntensity
    {
        get
        {
            var main = MainScene;
            var terrain = main?.Terrain;
            var player = main?.Player;
            if (terrain == null || player == null || !GodotObject.IsInstanceValid(player))
                return 1f;
            Vector3 local = terrain.ToLocal(player.GlobalPosition);
            float maxTilesX = WeatherPlaneMapping.VanillaMaxTilesX();
            float maxTilesY = VanillaMaxTilesY();
            float tileX = WeatherPlaneMapping.VanillaTileXAtLocalX(local.X);
            float num = maxTilesX * 0.5f - Mathf.Abs(tileX - maxTilesX * 0.5f);
            float num2 = 1f;
            float num3 = Mathf.Abs(WindSpeedCurrent);
            num2 += num3 * 1.25f;
            float num4 = Mathf.Clamp(MaxRaining, 0f, 1f);
            num2 += num4 * 1.25f;
            float num5 = 0f - (Mathf.Clamp((num - 380f) / 100f, 0f, 1f) * 0.5f - 0.25f);
            num2 += num5;
            float row = WorldRowAtLocalY(local.Y);
            float worldSurface = GlobalWorldSurfaceRow - 25f;
            float rockLayer = GlobalWorldRockRow;
            float denom = Mathf.Max(1f, rockLayer - worldSurface);
            float num6 = 1f - Mathf.Clamp(3f * ((row - worldSurface) / denom), 0f, 1f);
            num2 *= num6;
            float num7 = 0.9f - Mathf.Clamp((maxTilesY - row - 200f) / 300f, 0f, 1f) * 0.9f;
            num2 += num7;
            num2 += (1f - num6) * 0.75f;
            return Mathf.Clamp(num2, 0f, 2.5f);
        }
    }
    /// <summary>Vanilla SceneMetrics.CloseEnoughTo*Tower: WithinRangeOfNPC(type, 4000px).
    /// Celestial Pillar bosses map to NPC 517/422/507/493; 1 vanilla pixel = 0.5/16
    /// world units (PlayerMovementRules.PixelWorldSize), so 4000px = 125 world units.</summary>
    private bool WithinRangeOfCelestialPillar(string typeId, float rangePx = 4000f)
    {
        var main = MainScene;
        var bosses = main?.SpatialIndex?.ActiveBosses;
        var player = main?.Player;
        if (bosses == null || player == null || !GodotObject.IsInstanceValid(player))
            return false;
        float rangeWorld = rangePx * PlayerMovementRules.PixelWorldSize;
        float rangeSq = rangeWorld * rangeWorld;
        for (int i = bosses.Count - 1; i >= 0; i--)
        {
            var boss = bosses[i];
            if (boss == null || !GodotObject.IsInstanceValid(boss) || boss.IsDead) continue;
            if (boss.TypeId != typeId) continue;
            if (boss.GlobalPosition.DistanceSquaredTo(player.GlobalPosition) <= rangeSq)
                return true;
        }
        return false;
    }
    public bool CloseEnoughToSolarTower => WithinRangeOfCelestialPillar("SolarPillar");
    public bool CloseEnoughToVortexTower => WithinRangeOfCelestialPillar("VortexPillar");
    public bool CloseEnoughToNebulaTower => WithinRangeOfCelestialPillar("NebulaPillar");
    public bool CloseEnoughToStardustTower => WithinRangeOfCelestialPillar("StardustPillar");
    public bool CloseEnoughToAnyCelestialTower =>
        CloseEnoughToSolarTower || CloseEnoughToVortexTower ||
        CloseEnoughToNebulaTower || CloseEnoughToStardustTower;
    public bool SceneStateVortexMonolithFilterActive =>
        ActiveMonolithType == 0 && !CloseEnoughToAnyCelestialTower;
    public bool SceneStateNebulaMonolithFilterActive =>
        ActiveMonolithType == 1 && !CloseEnoughToAnyCelestialTower;
    public bool SceneStateStardustMonolithFilterActive =>
        ActiveMonolithType == 2 && !CloseEnoughToAnyCelestialTower;
    public bool SceneStateSolarMonolithFilterActive =>
        ActiveMonolithType == 3 && !CloseEnoughToAnyCelestialTower;
    public bool SceneStateMoonLordMonolithFilterActive =>
        ActiveMonolithType == 4 && !CloseEnoughToAnyCelestialTower;
    public bool SceneStateBloodMoonFilterActive => IsBloodMoon || BloodMoonMonolithActive;
    public bool SceneStateCrtFilterActive => CRTMonolithActive;
    public bool SceneStateRetroFilterActive => RetroMonolithActive;
    public bool SceneStateNoirFilterActive => NoirMonolithActive;
    public bool SceneStateEchoFilterActive => EchoMonolithActive;

    private float ComputeRainAtmoAtLocal(float localX, float localZ, float localY)
    {
        float tileRow = WorldRowAtLocalY(localY);
        return AtmosphereTransparencyForRows(tileRow, GlobalWorldSurfaceRow);
    }
    public float ComputeRainAtmoAtLocalForTest(float localX, float localZ, float localY) =>
        ComputeRainAtmoAtLocal(localX, localZ, localY);
    private float ComputeRainAtmoAt(Node3D player)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null || !GodotObject.IsInstanceValid(player)) return 1f;
        Vector3 local = terrain.ToLocal(player.GlobalPosition);
        return ComputeRainAtmoAtLocal(local.X, local.Z, local.Y);
    }

    /// <summary>Deterministic rain visual step for tests (no real-time frame dependency).</summary>
    public void AdvanceRainVisualsForTest(float seconds)
    {
        var player = MainScene?.Player;
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        UpdateRainVisuals(seconds, player);
    }

    private bool IsRainDropSolidAtWorld(Vector3 worldPosition, VoxelTool? tool)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null || tool == null) return false;
        Vector3 voxel = terrain.ToLocal(worldPosition);
        var cell = new Vector3I(
            Mathf.FloorToInt(voxel.X), Mathf.FloorToInt(voxel.Y), Mathf.FloorToInt(voxel.Z));
        if (!WorldPlan.IsWithinWorldBounds(cell.X, cell.Y, cell.Z)) return false;
        return Blocks.IsSolidModel((int)tool.GetVoxel(cell));
    }

    private bool IsRainDropWetAtWorld(Vector3 worldPosition)
    {
        var fluids = MainScene?.FluidSystem;
        if (fluids == null) return false;
        if (fluids.GetFluidAt(worldPosition) == FluidType.None) return false;
        // Full static volumes are exact AABBs; partial simulation cells use their
        // vanilla-ratio liquid surface height (FluidSystem.SimulatedCellSurfaceHeight).
        int level = fluids.GetSimulationLevelAt(worldPosition);
        if (level <= 0) return true;
        var terrain = MainScene?.Terrain;
        var cell = FluidSystem.WorldToCell(worldPosition);
        float cellBottom = terrain != null
            ? terrain.ToGlobal(new Vector3(cell.X + 0.5f, cell.Y, cell.Z + 0.5f)).Y
            : cell.Y * FluidSystem.CellSize;
        float frac = level / (float)FluidSystem.MaxCellLevel;
        float top = cellBottom + FluidSystem.CellSize *
            Mathf.Clamp(0.25f + 0.75f * frac, 0.25f, 1f) * 0.96f;
        return worldPosition.Y <= top;
    }

    private Camera3D? GetRainCamera() =>
        IsInsideTree() ? GetViewport()?.GetCamera3D() : null;

    /// <summary>Logical vanilla rain screen plane size. Uses actual viewport in normal
    /// rendering, RainViewportWidthOverrideForTest (16:9) in deterministic tests, and a
    /// 1920x1080 reference plane for tiny/headless viewports.</summary>
    private Vector2 GetRainScreenPlaneSize()
    {
        float overrideWidth = RainViewportWidthOverrideForTest;
        if (overrideWidth > 0f)
            return new Vector2(overrideWidth, overrideWidth * 9f / 16f);
        if (IsInsideTree())
        {
            var viewport = GetViewport();
            if (viewport != null)
            {
                Vector2 size = viewport.GetVisibleRect().Size;
                if (size.X >= 320f && size.Y >= 200f)
                    return size;
            }
        }
        return new Vector2(1920f, 1080f);
    }

    private bool TryProjectRainScreenPoint(Vector2 screenPoint, Vector2 screenSize,
        out Vector3 world) =>
        WeatherPlaneMapping.TryProjectScreenPoint(GetRainCamera(), screenSize,
            screenPoint, WeatherOverlay.WeatherProjectionDepth, out world);

    private WeatherPlaneMapping? CreateRainPlaneMapping(Vector2 screenSize) =>
        WeatherPlaneMapping.TryCreate(GetRainCamera(), MainScene?.Terrain, screenSize,
            WeatherOverlay.WeatherProjectionDepth);

    private bool TryProjectWorldRainScreen(Vector3 world, Vector2 screenSize,
        out Vector2 screenPoint)
    {
        screenPoint = default;
        var camera = GetRainCamera();
        if (camera == null || camera.IsPositionBehind(world)) return false;
        var viewport = IsInsideTree() ? GetViewport() : null;
        if (viewport == null) return false;
        Vector2 actualSize = viewport.GetVisibleRect().Size;
        if (actualSize.X <= 0f || actualSize.Y <= 0f) return false;
        Vector2 pixel = camera.UnprojectPosition(world);
        screenPoint = new Vector2(
            pixel.X / actualSize.X * screenSize.X,
            pixel.Y / actualSize.Y * screenSize.Y);
        return true;
    }

    /// <summary>Vanilla Collision.WetCollision(Position, 2, 2) reduces the probe to
    /// Rectangle(Position.X, Position.Y + 1, 2, 1):
    /// center = Position + (1,1); num=min(10,2)=2; num2=min(2/2,2)=1;
    /// vector = center - (num/2, num2/2) = Position + (0,1).</summary>
    private static Rect2 WetProbeRect(Vector2 position) =>
        new(position.X, position.Y + 1f, 2f, 1f);

    public Godot.Collections.Array<Vector3I> RainScreenRectVoxelCellsForTest(
        Vector2 origin, float width = 2f, float height = 2f)
    {
        var result = new Godot.Collections.Array<Vector3I>();
        var mapping = CreateRainPlaneMapping(GetRainScreenPlaneSize());
        if (mapping == null) return result;
        var scan = new List<Vector3I>(8);
        mapping.CollectIntersectingCellsByTile(
            new Rect2(origin, new Vector2(width, height)), scan);
        foreach (Vector3I cell in scan) result.Add(cell);
        return result;
    }

    public Godot.Collections.Array<Vector2I> RainScreenRectVanillaTilesForTest(
        Vector2 origin, float width = 2f, float height = 2f)
    {
        var result = new Godot.Collections.Array<Vector2I>();
        var mapping = CreateRainPlaneMapping(GetRainScreenPlaneSize());
        if (mapping == null) return result;
        var tiles = new List<Vector2I>(6);
        mapping.CollectVanillaTilesForScreenRect(
            new Rect2(origin, new Vector2(width, height)), tiles,
            clampToSolidCollisionRange: true);
        foreach (Vector2I tile in tiles) result.Add(tile);
        return result;
    }

    public Godot.Collections.Array<Vector2I> RainScreenPointVanillaTileForTest(
        Vector2 screenPoint)
    {
        var result = new Godot.Collections.Array<Vector2I>();
        var mapping = CreateRainPlaneMapping(GetRainScreenPlaneSize());
        if (mapping != null && mapping.TryScreenPointToVanillaTile(screenPoint,
                out Vector2I tile))
            result.Add(tile);
        return result;
    }

    public Vector3I RainVanillaTileCellForTest(Vector2I tile)
    {
        var mapping = CreateRainPlaneMapping(GetRainScreenPlaneSize());
        return mapping != null && mapping.TryVanillaTileToCell(tile, out Vector3I cell)
            ? cell : new Vector3I(int.MinValue, int.MinValue, int.MinValue);
    }

    public Godot.Collections.Array<Vector3I> RainCellsForVanillaTileForTest(Vector2I tile)
    {
        var result = new Godot.Collections.Array<Vector3I>();
        var mapping = CreateRainPlaneMapping(GetRainScreenPlaneSize());
        if (mapping == null) return result;
        var cells = new List<Vector3I>(4);
        mapping.CollectCellsForVanillaTile(tile, cells);
        foreach (Vector3I cell in cells) result.Add(cell);
        return result;
    }

    public Godot.Collections.Array<Vector2I> SnowScreenPointVanillaTileForTest(
        Vector2 screenPoint) =>
        _weatherOverlay?.SnowScreenPointVanillaTileForTest(screenPoint) ??
            new Godot.Collections.Array<Vector2I>();

    public Godot.Collections.Array<Vector2I> SnowScreenRectVanillaTilesForTest(
        Vector2 center, float width = 10f, float height = 10f) =>
        _weatherOverlay?.SnowScreenRectVanillaTilesForTest(center, width, height) ??
            new Godot.Collections.Array<Vector2I>();

    public Vector3I SnowVanillaTileCellForTest(Vector2I tile) =>
        _weatherOverlay?.VanillaTileCellForTest(tile) ??
            new Vector3I(int.MinValue, int.MinValue, int.MinValue);

    public Godot.Collections.Array<Vector3I> SnowCellsForVanillaTileForTest(Vector2I tile) =>
        _weatherOverlay?.SnowCellsForVanillaTileForTest(tile) ??
            new Godot.Collections.Array<Vector3I>();

    public bool IsRainSpawnBlockedAtScreenForTest(Vector2 screenPoint)
    {
        var mapping = CreateRainPlaneMapping(GetRainScreenPlaneSize());
        using var tool = MainScene?.Terrain?.GetVoxelTool();
        if (mapping == null) return false;
        if (!WorldPlan.RemixTerrainActive)
        {
            mapping.TryScreenPointToVanillaTile(screenPoint, out Vector2I tile);
            tile = new Vector2I(
                Math.Clamp(tile.X, 0, WeatherPlaneMapping.VanillaMaxTilesX() - 1),
                Math.Clamp(tile.Y, 0, WeatherPlaneMapping.VanillaMaxTilesY() - 1));
            if (mapping.TryVanillaTileToCell(tile, out Vector3I cell))
            {
                if (HasAnyWallAtCell(cell)) return true;
                if (tool != null && MainScene?.Terrain != null)
                {
                    tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
                    if (WorldPlan.IsWithinWorldBounds(cell.X, cell.Y, cell.Z) &&
                        Blocks.IsSolidModel((int)tool.GetVoxel(cell)))
                        return true;
                }
            }
        }
        return false;
    }

    /// <summary>Vanilla Collision.SolidCollision(position, 2, 2) mapped through the
    /// unified WeatherPlaneMapping: exact 2D screen rect vs voxel-cell clipping
    /// (no projected AABB over-inclusion), then query the existing 3D solid backend.</summary>
    private bool IsRainScreenSolidCollision(Vector2 position, WeatherPlaneMapping mapping,
        VoxelTool? tool)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null || tool == null) return false;
        var cells = new List<Vector3I>(8);
        mapping.CollectIntersectingCellsByTile(
            new Rect2(position, new Vector2(2f, 2f)), cells);
        foreach (Vector3I cell in cells)
        {
            Vector3 cellWorld = terrain.ToGlobal(new Vector3(
                cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f));
            if (IsRainDropSolidAtWorld(cellWorld, tool)) return true;
        }
        return false;
    }

    /// <summary>Vanilla Collision.WetCollision(position, 2, 2): exact inner 2x1 px
    /// screen rectangle (x, y+1) clipped against fluid volume/simulation-cell world
    /// bounds and the global lava half-space; the existing 3D fluid query validates
    /// the clipped intersection point (including partial simulation-cell height).</summary>
    private bool IsRainScreenWetCollision(Vector2 position, WeatherPlaneMapping mapping)
    {
        var fluids = MainScene?.FluidSystem;
        if (fluids == null) return false;
        Rect2 probe = WetProbeRect(position);
        // Static fluid volumes (oceans, lakes, test boxes, explicit underworld lava).
        // FORMAL IRRECONCILABLE MAPPING: vanilla Collision.WetCollision iterates a 2D
        // tile array and tests each tile's 16x16 liquid rectangle (256 liquid units ->
        // height/offset). 3D FluidSystem static volumes are continuous world-space AABBs
        // with no per-tile liquid array or 16px lattice, so no faithful inverse per-tile
        // lookup exists without inventing liquid levels. The chosen faithful 3D mapping
        // is exact world-AABB clipping against the vanilla inner 2x1px wet probe, then
        // validating the clipped interior point through the 3D fluid backend; simulation
        // cells (which do have per-cell liquid levels) use explicit 16px tile-grid cells.
        foreach (var volume in fluids.Volumes)
        {
            if (volume.Type == FluidType.None) continue;
            if (mapping.TryIntersectRectWithWorldBounds(probe, volume.Bounds,
                    out Vector3 worldPoint) &&
                IsRainDropWetAtWorld(worldPoint))
                return true;
        }
        // Simulation cells exactly overlapped by the wet probe rect.
        var terrain = MainScene?.Terrain;
        if (terrain != null)
        {
            var cells = new List<Vector3I>(8);
            mapping.CollectIntersectingCellsByTile(probe, cells);
            float scaleY = terrain.GlobalTransform.Basis.Y.Length();
            foreach (Vector3I cell in cells)
            {
                Vector3 centerWorld = terrain.ToGlobal(new Vector3(
                    cell.X + 0.5f, cell.Y + 0.5f, cell.Z + 0.5f));
                int level = fluids.GetSimulationLevelAt(centerWorld);
                if (level <= 0) continue;
                float frac = level / (float)FluidSystem.MaxCellLevel;
                float surfaceWorldHeight = FluidSystem.CellSize *
                    Mathf.Clamp(0.25f + 0.75f * frac, 0.25f, 1f) * 0.96f;
                float localTop = cell.Y + (scaleY > 0.0001f
                    ? surfaceWorldHeight / scaleY
                    : surfaceWorldHeight / FluidSystem.CellSize);
                Vector3 worldMin = new(float.PositiveInfinity, float.PositiveInfinity,
                    float.PositiveInfinity);
                Vector3 worldMax = new(float.NegativeInfinity, float.NegativeInfinity,
                    float.NegativeInfinity);
                for (int ix = 0; ix <= 1; ix++)
                    for (int iy = 0; iy <= 1; iy++)
                        for (int iz = 0; iz <= 1; iz++)
                        {
                            Vector3 corner = terrain.ToGlobal(new Vector3(
                                cell.X + ix, iy == 0 ? cell.Y : localTop, cell.Z + iz));
                            worldMin = worldMin.Min(corner);
                            worldMax = worldMax.Max(corner);
                        }
                var bounds = new Aabb(worldMin, worldMax - worldMin);
                if (mapping.TryIntersectRectWithWorldBounds(probe, bounds,
                        out Vector3 wetPoint) &&
                    IsRainDropWetAtWorld(wetPoint))
                    return true;
            }
        }
        // FluidSystem global lava sea below local Y thresholds.
        float lavaMaxY = WorldPlan.RemixTerrainActive ? -206.5f : -85f;
        if (mapping.TryIntersectRectWithWorldMaxY(probe, lavaMaxY, out Vector3 lavaPoint) &&
            IsRainDropWetAtWorld(lavaPoint))
            return true;
        return false;
    }

    public bool IsRainSolidCollisionAtScreenForTest(Vector2 position)
    {
        using var tool = MainScene?.Terrain?.GetVoxelTool();
        var mapping = CreateRainPlaneMapping(GetRainScreenPlaneSize());
        if (tool == null || mapping == null) return false;
        tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
        return IsRainScreenSolidCollision(position, mapping, tool);
    }

    public bool IsRainWetCollisionAtScreenForTest(Vector2 position)
    {
        var mapping = CreateRainPlaneMapping(GetRainScreenPlaneSize());
        return mapping != null && IsRainScreenWetCollision(position, mapping);
    }

    private void UpdateRainVisuals(float dt, Node3D player)
    {
        if (_rainContainer == null || _rainDropMultiMesh == null) return;
        UpdateRainSplashes(dt);
        CurrentWaterStyle = Mathf.Clamp(CalculateWaterStyle(), 0, 13);
        // Vanilla SceneMetrics: ZoneRain = Main.raining && SurfaceAtmospherics;
        // ZoneSandstorm clears ZoneRain; Rain.MakeRain also returns while
        // Main.shimmerAlpha > 0.
        bool surface = Cycle == null || Cycle.CurrentDepth == DepthLayer.Surface;
        bool zoneRain = IsRaining && surface && ShimmerAlpha <= 0f &&
            !(SandstormHappening && SandstormZoneVisible);
        float cloudAlpha = Mathf.Clamp(CloudAlpha, 0f, 1f);
        float snowCoverage = SnowCoverageOverrideForTest >= 0f
            ? Mathf.Clamp(SnowCoverageOverrideForTest, 0f, 1f)
            : _rainSnowCoverage;
        // SetBlizzardForTest forces a full snow-biome blizzard for showcases/tests.
        if (_blizzardForcedForTest) snowCoverage = 1f;
        float snowFactor = snowCoverage * snowCoverage;
        float rainAtmo = ComputeRainAtmoAt(player);
        CurrentRainAtmo = rainAtmo;

        // Vanilla Rain.NewRain exact order/truncation:
        // int(maxRain*cloudAlpha), gfx factor (1+gfx)/2 if <0.9,
        // *(1 - snowCoverage^2), then *atmo^9; atmo < 0.4 => 0.
        int maxActive = (int)(RainDropPoolSize * cloudAlpha);
        if (maxActive > RainDropPoolSize) maxActive = RainDropPoolSize;
        float gfxFactor = (Mathf.Clamp(GfxQuality, 0f, 1f) + 1f) * 0.5f;
        if (gfxFactor < 0.9f)
            maxActive = (int)(maxActive * gfxFactor);
        maxActive = (int)(maxActive * (1f - snowFactor));
        maxActive = (int)((double)maxActive * Math.Pow(rainAtmo, 9.0));
        if (rainAtmo < 0.4f) maxActive = 0;
        maxActive = Mathf.Clamp(maxActive, 0, RainDropPoolSize);
        LastRainMaxActiveForTest = maxActive;

        // Vanilla Rain.MakeRain per-tick spawn attempt count:
        // num = (screenWidth/1920) * 25 * (0.25 + cloudAlpha); AnyDanger scales
        // the attempt count by 5% (floored to 1 when original > 1), not the cap.
        float spawnNum = 0f;
        if (zoneRain && cloudAlpha > 0.001f)
        {
            float viewportWidth = RainViewportWidthOverrideForTest > 0f
                ? RainViewportWidthOverrideForTest : 1920f;
            if (RainViewportWidthOverrideForTest <= 0f)
            {
                var viewport = IsInsideTree() ? GetViewport() : null;
                if (viewport != null) viewportWidth = viewport.GetVisibleRect().Size.X;
            }
            spawnNum = (viewportWidth / 1920f) * 25f * (0.25f + cloudAlpha);
            if (RainAnyDanger())
            {
                float original = spawnNum;
                spawnNum *= 0.05f;
                if (original > 1f && spawnNum < 1f) spawnNum = 1f;
            }
        }
        RainSpawnAttemptsPerTickForTest = spawnNum;

        int visibleCount = 0;
        for (int i = 0; i < RainDropPoolSize; i++)
            if (_rainDropVisible[i]) visibleCount++;
        bool canSpawn = zoneRain && cloudAlpha > 0.001f && maxActive > 0;
        bool active = visibleCount > 0 || canSpawn;
        _rainContainer.Visible = active;
        if (_rainDropMesh != null) _rainDropMesh.Visible = active;
        if (!active)
        {
            _rainDropMultiMesh.VisibleInstanceCount = 0;
            return;
        }
        Vector2 screenSize = GetRainScreenPlaneSize();
        float ticks = Mathf.Max(0f, dt * 60f);
        _rainContainer.GlobalPosition = Vector3.Zero;
        var weatherTerrain = MainScene?.Terrain;
        using var weatherTool = weatherTerrain?.GetVoxelTool();
        if (weatherTool != null)
            weatherTool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
        var weatherMapping = CreateRainPlaneMapping(screenSize);

        // Vanilla MakeRain spawn attempts (ceil of float loop count per tick).
        // Existing drops are never trimmed when NewRain cap lowers: they keep
        // falling (Rain.Update) and only new spawns are gated by the cap.
        if (canSpawn && spawnNum > 0f && visibleCount < maxActive)
        {
            int attempts = Mathf.Clamp(
                Mathf.CeilToInt(spawnNum * ticks), 0, 2000);
            for (int attempt = 0; attempt < attempts && visibleCount < maxActive; attempt++)
            {
                int slot = -1;
                for (int i = 0; i < RainDropPoolSize; i++)
                {
                    if (!_rainDropVisible[i]) { slot = i; break; }
                }
                if (slot < 0) break;
                if (!ResetRainDrop(slot, weatherMapping, weatherTool)) continue;
                _rainDropVisible[slot] = true;
                visibleCount++;
            }
        }

        // Vanilla Rain.GetRainFallVelocity() = (windSpeedCurrent * 18, 14) px/tick;
        // logical drops move in screen-plane pixels (+X right, +Y down).
        Vector2 fallVelocityPx = RainFallVelocityPxPerTick;
        float tilt = Mathf.Atan2(fallVelocityPx.X, fallVelocityPx.Y);
        var camera = GetRainCamera();
        Basis cameraBasis = camera != null ? camera.GlobalBasis : Basis.Identity;
        var rainTerrain = weatherTerrain;
        var rainTool = weatherTool;
        var rainMapping = weatherMapping;
        int renderIndex = 0;
        for (int i = 0; i < RainDropPoolSize; i++)
        {
            if (!_rainDropVisible[i]) continue;
            float dropScale = i < _rainDropScale.Length ? _rainDropScale[i] : 1f;
            Vector2 previousScreen = _rainDropScreenPosition[i];
            Vector2 velocityPx = fallVelocityPx * dropScale;
            Vector2 delta = velocityPx * ticks;
            Vector2 nextScreen = previousScreen + delta;
            bool nextProjected = TryProjectRainScreenPoint(nextScreen, screenSize,
                out Vector3 nextWorld);
            Vector2? hitScreen = null;
            int hitKind = 0;
            // Vanilla Rain.Update checks SolidCollision(position, 2, 2) then
            // WetCollision(position, 2, 2) after moving. Sub-sample aggregated dt in
            // <=0.5 voxel steps on the camera weather plane so thin cells/liquids are
            // not tunnelled; each sample is the exact 2x2 px screen rectangle mapped
            // to actual 3D world cells/fluid volumes via the existing world queries.
            if (!RainGroundCollisionDisabledForTest && rainTerrain != null &&
                rainMapping != null && ticks > 0f && delta.LengthSquared() > 0.0000001f)
            {
                int steps = 1;
                if (nextProjected &&
                    TryProjectRainScreenPoint(previousScreen, screenSize,
                        out Vector3 prevWorld))
                {
                    Vector3 localPrev = rainTerrain.ToLocal(prevWorld);
                    Vector3 localNext = rainTerrain.ToLocal(nextWorld);
                    float maxDelta = Mathf.Max(Mathf.Abs(localNext.X - localPrev.X),
                        Mathf.Max(Mathf.Abs(localNext.Y - localPrev.Y),
                            Mathf.Abs(localNext.Z - localPrev.Z)));
                    steps = Mathf.Clamp(Mathf.CeilToInt(maxDelta / 0.5f), 1, 256);
                }
                for (int step = 1; step <= steps; step++)
                {
                    float t = step / (float)steps;
                    Vector2 sampleScreen = previousScreen + delta * t;
                    if (IsRainScreenSolidCollision(sampleScreen, rainMapping, rainTool))
                    {
                        hitScreen = sampleScreen;
                        hitKind = 1;
                        break;
                    }
                    if (IsRainScreenWetCollision(sampleScreen, rainMapping))
                    {
                        hitScreen = sampleScreen;
                        hitKind = 2;
                        break;
                    }
                }
            }
            // Vanilla Rain.Update has no horizontal screen-bound cull; drops stay
            // active while slanted by wind until collision or offscreen-bottom removal.
            bool belowWorld = nextScreen.Y > screenSize.Y + 100f;
            if (hitScreen.HasValue)
            {
                Vector2 hit = hitScreen.Value;
                LastRainCollisionKindForTest = hitKind;
                // Vanilla Rain.Update: Dust.NewDust(position - velocity, 2, 2, water)
                // with width 2 < 5 => 5-4=1 roll => +4 jitter, then position.X -= 2 and
                // position.Y += 2 => logical dust top-left = old position + (2, 6) px.
                Vector2 dustScreen = hit - velocityPx + new Vector2(2f, 6f);
                SpawnRainSplashAtScreen(dustScreen, velocityPx);
                _rainDropVisible[i] = false;
                continue;
            }
            if (belowWorld)
            {
                _rainDropVisible[i] = false;
                continue;
            }
            _rainDropScreenPosition[i] = nextScreen;
            if (!nextProjected) continue;
            Vector3 localNextPos = _rainContainer.ToLocal(nextWorld);
            // Camera-facing quad using Rain.png water-style frame; 0.55 base length
            // (40px sprite aspect with 0.03 width = 0.60 quad height).
            Basis spriteBasis = cameraBasis * Basis.FromEuler(new Vector3(0f, 0f, tilt));
            float lengthScale = (0.55f / 0.60f) * (0.65f + 0.75f * CloudAlpha) * dropScale;
            spriteBasis = spriteBasis.Scaled(new Vector3(dropScale, lengthScale, 1f));
            _rainDropMultiMesh.SetInstanceTransform(renderIndex,
                new Transform3D(spriteBasis, localNextPos));
            int type = Mathf.Clamp(_rainDropType[i], 0, 41);
            _rainDropMultiMesh.SetInstanceCustomData(renderIndex, new Color(type, 0, 0, 1));
            renderIndex++;
        }
        _rainDropMultiMesh.VisibleInstanceCount = renderIndex;
    }

    /// <summary>Network snapshot rain flag (vanilla Main.raining) without full weather payload.</summary>
    public void ApplyNetworkRainFlag(bool raining)
    {
        if (raining)
        {
            IsRaining = true;
            if (MaxRaining <= 0f) MaxRaining = 0.5f;
            if (CloudAlpha <= 0f) CloudAlpha = MaxRaining;
        }
        else
        {
            IsRaining = false;
            RainTime = 0;
            MaxRaining = 0f;
            CloudAlpha = 0f;
        }
        SyncRainVisualState();
        UpdateWindyDayState();
    }

    /// <summary>Host-authoritative weather state applied on multiplayer clients.</summary>
    public void ApplyNetworkWeatherSnapshot(
        bool raining, float maxRaining, float cloudAlpha, float rainTime,
        float windCurrent, float windTarget,
        bool sandstormHappening, int sandstormTimeLeft, float sandstormSeverity,
        float sandstormIntendedSeverity, float cloudBgActiveTicks, float cloudBgAlpha, int numClouds,
        int coinRain)
    {
        CoinRain = Math.Max(0, coinRain);
        IsRaining = raining;
        MaxRaining = Mathf.Clamp(maxRaining, 0f, 1f);
        CloudAlpha = Mathf.Clamp(cloudAlpha, 0f, 1f);
        RainTime = rainTime;
        WindSpeedCurrent = Mathf.Clamp(windCurrent, -1.25f, 1.25f);
        WindSpeedTarget = Mathf.Clamp(windTarget, -WindMaxAbs, WindMaxAbs);
        SandstormHappening = sandstormHappening;
        _sandstormTimeLeftTicks = Mathf.Max(0f, sandstormTimeLeft);
        SandstormSeverity = Mathf.Clamp(sandstormSeverity, 0f, 1f);
        SandstormIntendedSeverity = sandstormIntendedSeverity;
        _cloudBgActiveTicks = cloudBgActiveTicks;
        CloudBackgroundAlpha = Mathf.Clamp(cloudBgAlpha, 0f, 1f);
        NumClouds = Mathf.Clamp(numClouds, 0, 200);
        _numCloudsTemp = NumClouds;
        UpdateBlizzardState(0f);
        SyncRainVisualState();
        UpdateWindyDayState();
    }

    /// <summary>Vanilla Main.UpdateTime rainTime countdown, ChangeRain roll and natural rain start.</summary>
    private void UpdateRainTimeAndNaturalStart(double ticks)
    {
        if (ticks <= 0.0) return;
        float t = (float)ticks;
        if (LadyBugRainBoost > 0)
            LadyBugRainBoost = Math.Max(0, LadyBugRainBoost - Mathf.RoundToInt(t));
        if (IsRaining)
        {
            RainTime -= ticks;
            if (RainTime <= 0.0)
            {
                StopRain();
                return;
            }
            // Vanilla num = 86400 / dayRate / 24 = 3600; rand.Next(num * 2) == 0.
            float chance = 1f - Mathf.Pow(1f - 1f / (CloudBgHourTicks * 2f), t);
            float roll = RainChangeRollForTest >= 0f ? RainChangeRollForTest : GD.Randf();
            if (roll < chance)
                ChangeRain();
            return;
        }
        if (IsSlimeRain || LanternNightActive || NextNightIsLanternNight) return;
        if (!HasPlayerWith120MaxLife()) return;
        float p1 = 1f / (CloudBgDayTicks * 5.75f);
        float p2 = _cloudBgActiveTicks >= 1f ? 1f / (CloudBgDayTicks * 4.25f) : 0f;
        float p3 = _cloudBgActiveTicks < 1f && LadyBugRainBoost > 0 ? 1f / CloudBgDayTicks : 0f;
        float perTick = p1 + (1f - p1) * (p2 + (1f - p2) * p3);
        float naturalChance = 1f - Mathf.Pow(1f - perTick, t);
        float naturalRoll = RainNaturalStartRollForTest >= 0f ? RainNaturalStartRollForTest : GD.Randf();
        if (naturalRoll < naturalChance)
            StartRain();
    }

    /// <summary>Vanilla Main.UpdateTime: LanternNight.LanternsUp clears overcast and stops rain.</summary>
    private void ApplyLanternNightWeatherEffect()
    {
        _cloudBgActiveTicks = 0f;
        if (NumClouds > 30) NumClouds = 30;
        if (_numCloudsTemp > 30) _numCloudsTemp = 30;
        if (IsRaining)
            StopRain();
    }

    public void AddLadyBugRainBoost() => AddLadyBugRainBoost(LadyBugRainTimeTicks);

    public void AddLadyBugRainBoost(int ticks)
    {
        LadyBugRainBoost = Math.Min(MaxLadyBugRainBoostTicks,
            LadyBugRainBoost + Math.Max(0, ticks));
    }

    /// <summary>
    /// Vanilla NPC.LadyBugKilled: +1800 ticks of rain boost (cap 18000) and
    /// distance-scaled bad luck on the local player for kills/catches/bait use.
    /// </summary>
    public void NotifyLadyBugKilled(Vector3 worldPosition, bool goldLadyBug)
    {
        AddLadyBugRainBoost();
        MainScene?.Player?.ApplyLadyBugKilledLuck(worldPosition, goldLadyBug);
    }

    public WeatherSaveData CaptureWeatherSave() => new()
    {
        Raining = IsRaining,
        RainTime = (int)Math.Round(RainTime),
        MaxRaining = MaxRaining,
        NumClouds = NumClouds,
        WindSpeedTarget = WindSpeedTarget,
        CloudBgActiveTicks = _cloudBgActiveTicks,
        SandstormHappening = SandstormHappening,
        SandstormTimeLeft = SandstormTimeLeft,
        SandstormSeverity = SandstormSeverity,
        SandstormIntendedSeverity = SandstormIntendedSeverity,
        CoinRain = CoinRain,
        SlimeRainActive = IsSlimeRain,
        SlimeRainTimeLeft = _slimeRainTimeLeft,
        SlimeRainCooldown = _slimeRainCooldown,
    };

    /// <summary>
    /// Vanilla WorldFile.Load / SetOngoingToTemps weather fields: rain/maxRaining/
    /// rainTime restored with cloudAlpha=maxRaining, cloudBGActive delay re-rolled
    /// after using the saved active value for cloudBGAlpha, wind target/current,
    /// numClouds, sandstorm and slime rain state.
    /// </summary>
    public void RestoreWeatherSave(WeatherSaveData? data)
    {
        if (data == null) return;
        IsRaining = data.Raining;
        RainTime = Math.Max(0, data.RainTime);
        MaxRaining = Mathf.Clamp(data.MaxRaining, 0f, 1f);
        CloudAlpha = MaxRaining;
        NumClouds = Mathf.Clamp(data.NumClouds, 0, 200);
        _numCloudsTemp = NumClouds;
        WindSpeedTarget = Mathf.Clamp(data.WindSpeedTarget, -WindMaxAbs, WindMaxAbs);
        WindSpeedCurrent = WindSpeedTarget;
        CloudBackgroundAlpha = data.CloudBgActiveTicks >= 1f ? 1f : 0f;
        var rng = new RandomNumberGenerator
        {
            Seed = WorldPlan.HashSeed(WorldPlan.Seed, 0xC10Du),
        };
        _cloudBgActiveTicks = -Mathf.RoundToInt(rng.RandfRange(8640f, 86399f));
        SandstormHappening = data.SandstormHappening;
        _sandstormTimeLeftTicks = Mathf.Max(0f, data.SandstormTimeLeft);
        SandstormSeverity = Mathf.Clamp(data.SandstormSeverity, 0f, 1f);
        SandstormIntendedSeverity = data.SandstormIntendedSeverity;
        CoinRain = Math.Max(0, data.CoinRain);
        IsSlimeRain = data.SlimeRainActive;
        _slimeRainTimeLeft = Math.Max(0f, data.SlimeRainTimeLeft);
        _slimeRainCooldown = Math.Max(0f, data.SlimeRainCooldown);
        UpdateWindyDayState();
        SyncRainVisualState();
    }

    /// <summary>Vanilla Main.UpdateWindyDayState (0.34/0.4 and 0.4/0.5 hysteresis).</summary>
    private void UpdateWindyDayState()
    {
        if (CloudAlpha == 0f)
        {
            _stormMusic = false;
            if (Cycle == null || Cycle.IsNight ||
                Cycle.Minutes < WindyWindowStartMinutes || Cycle.Minutes > WindyWindowEndMinutes)
            {
                _windyDayMusic = false;
                return;
            }
            if (Math.Abs(WindSpeedTarget) < WindyMinWind)
                _windyDayMusic = false;
            if (Math.Abs(WindSpeedTarget) >= WindyMaxWind)
                _windyDayMusic = true;
            return;
        }
        if (CloudAlpha < StormMinRain || Math.Abs(WindSpeedTarget) < WindyMinWind)
            _stormMusic = false;
        else if (CloudAlpha >= StormMaxRain && Math.Abs(WindSpeedTarget) >= WindyMaxWind)
            _stormMusic = true;
        if (WorldPlan.RemixTerrainActive)
            _stormMusic = false;
        else
            _windyDayMusic = false;
    }

    private void UpdateCloudAlpha(float ticks)
    {
        if (ticks <= 0f) return;
        float step = 0.0005f * ticks;
        if (IsRaining)
            CloudAlpha = Mathf.MoveToward(CloudAlpha, MaxRaining, step);
        else
            CloudAlpha = Mathf.MoveToward(CloudAlpha, 0f, step);
        SyncRainVisualState();
    }

    /// <summary>Deterministic / showcase controls for the weather simulation.</summary>
    public void SetWindForTest(float current, float target)
    {
        WindSpeedCurrent = Mathf.Clamp(current, -1.25f, 1.25f);
        WindSpeedTarget = Mathf.Clamp(target, -WindMaxAbs, WindMaxAbs);
        UpdateWindyDayState();
    }

    public void SetBlizzardForTest(bool active)
    {
        _blizzardForcedForTest = active;
        UpdateBlizzardState(0f);
    }

    /// <summary>Test hook for WorldGen.Skyblock.lowTiles -> SceneMetrics 300 thresholds.</summary>
    public void SetSkyblockForTest(bool skyblockWorld, bool lowTiles = true)
    {
        WorldPlan.SetSkyblockWorld(skyblockWorld, lowTiles);
        UpdateBlizzardState(0f);
    }

    /// <summary>Deterministic overlay Tick step for sky opacity fade tests.</summary>
    public void AdvanceWeatherOverlayForTest(float seconds) => _weatherOverlay?.Tick(seconds);
    public void AdvanceWeatherVisualsForTest(float seconds) => UpdateWeatherVisuals(seconds);

    private void AdvanceOutsideWeatherEffectIntensity(float ticks)
    {
        if (ticks > 0f)
        {
            float target = _playerBehindBackwall ? -0.1f : 1.1f;
            _outsideWeatherEffectIntensityBackingValue = Mathf.MoveToward(
                _outsideWeatherEffectIntensityBackingValue, target, 0.005f * ticks);
        }
        OutsideWeatherEffectIntensity = Mathf.Clamp(_outsideWeatherEffectIntensityBackingValue, 0f, 1f);
    }

    /// <summary>Deterministic SceneState outsideWeatherEffectIntensity step for tests.</summary>
    public void AdvanceOutsideWeatherEffectIntensityForTest(float seconds) =>
        AdvanceOutsideWeatherEffectIntensity(seconds * 60f);

    public void SetSandstormZoneForTest(bool inZone)
    {
        _sandstormZoneForcedForTest = inZone;
        if (inZone)
        {
            _backgroundStyle = 2;
            _backgroundDelay = 0f;
        }
        _weatherOverlay?.QueueRedraw();
    }

    public void SetWindCountersForTest(float windCounterTicks, float extremeWindCounterTicks)
    {
        _windCounterTicks = windCounterTicks;
        _extremeWindCounterTicks = extremeWindCounterTicks;
    }

    public void SetNumCloudsForTest(int clouds)
    {
        NumClouds = Mathf.Clamp(clouds, 0, 200);
        _numCloudsTemp = NumClouds;
    }

    public void SetNumCloudsForTest(int clouds, int temp)
    {
        NumClouds = Mathf.Clamp(clouds, 0, 200);
        _numCloudsTemp = Mathf.Clamp(temp, -20, 200);
    }

    /// <summary>Deterministic automatic step (wind targets + clouds + lightning schedule).</summary>
    public void AdvanceAutomaticWeatherForTest(float seconds)
    {
        if (seconds <= 0f) return;
        AdvanceWeatherClock(seconds);
        AdvanceWeatherSimulation(seconds, automatic: true);
    }

    public void AdvanceBlizzardAudioForTest(float seconds) => UpdateBlizzardAudio(seconds);

    private void UpdateBlizzardState(float dt)
    {
        _snowBiomeScanTimer -= dt;
        if (_snowBiomeScanTimer <= 0f || dt <= 0f)
        {
            _snowBiomeScanTimer = 0.5f;
            var player = MainScene?.Player;
            if (player != null && GodotObject.IsInstanceValid(player))
                ScanSceneTileMetrics(player);
            else
            {
                _playerSnowTileCount = 0;
                _playerDesertSandTileCount = 0;
                _playerRawSandTileCount = 0;
                _playerOceanSandTileCount = 0;
                _playerSandstormYellowTileCount = 0;
                _playerSandstormPurpleTileCount = 0;
                _playerSandstormCrimsonTileCount = 0;
                _playerSandstormHallowTileCount = 0;
                _playerEvilTileCount = 0;
                _playerBloodTileCount = 0;
                _playerHolyTileCount = 0;
                _playerHoneyBlockCount = 0;
                _playerJungleTileCount = 0;
                _playerMushroomTileCount = 0;
                _playerGraveyardTileCount = 0;
                _playerSunflowerTileCount = 0;
                _playerShimmerTileCount = 0;
                _playerDungeonTileCount = 0;
                _sceneMetricsPlayerHasDungeonWall = false;
                _sceneMetricsPlayerRow = float.NaN;
                _activeMonolithType = -1;
                _bloodMoonMonolith = false;
                _sceneShimmerMonolithState = 0;
                _crtMonolith = false;
                _retroMonolith = false;
                _noirMonolith = false;
                _radioThingMonolith = false;
                _echoMonolithActive = false;
                _partyMonolithCount = 0;
                _sceneMetricsPlayerInOceanDepth = false;
                _playerBehindBackwall = false;
                _rainSnowCoverage = 0f;
            }
            _playerInSnowBiome = _playerSnowTileCount >= SnowTileThreshold;
            _playerInDesertBiome = _playerDesertSandTileCount >= DesertTileThreshold;
        }
        // Vanilla SceneMetrics.ZoneRain = Main.raining && SurfaceAtmospherics,
        // cleared only when ZoneSandstorm (player in desert during sandstorm);
        // SceneState blizzard = ZoneRain && ZoneSnow.
        BlizzardActive = ZoneRain && (_blizzardForcedForTest || _playerInSnowBiome);
    }

    public void SetLightningFlashForTest(float flash, bool bolt = true)
    {
        LightningFlash = Mathf.Clamp(flash, 0f, 1f);
        _lightningSpeed = 0f;
        _thunderDelayTicks = 0f;
        LightningBoltVisible = bolt && LightningFlash > 0f;
        _weatherOverlay?.QueueRedraw();
    }

    /// <summary>Advance wind smoothing, sandstorm timers and severity (deterministic API).</summary>
    public void AdvanceWeatherAtmosphere(float seconds)
    {
        if (seconds <= 0f) return;
        AdvanceWeatherSimulation(seconds, automatic: false);
    }

    private void AdvanceWeatherSimulation(float dt, bool automatic)
    {
        UpdateBlizzardState(dt);
        float ticks = dt * 60f;
        if (automatic)
        {
            AdvanceWindTargets(ticks);
        }
        UpdateWindCurrent(ticks);
        UpdateCloudAlpha(ticks);
        UpdateSandstorm(ticks, automatic);
        UpdateCloudBackground(ticks);
        if (automatic)
        {
            UpdateWeatherClouds(ticks);
            UpdateCoinRain(ticks);
            TryScheduleLightning(ticks);
            AdvanceStormLightning(ticks);
        }
        UpdateWindyDayState();
    }

    /// <summary>
    /// Vanilla WorldGen.UpdateWorld coin rain: only while raining and not storming;
    /// Main.rand.Next(30) == 0 drops Copper/Silver/Gold coin stacks and decrements
    /// coinRain by the dropped value (cap 390 active drops resets coinRain).
    /// </summary>
    private void UpdateCoinRain(float ticks)
    {
        if (CoinRain <= 0) return;
        if (!IsRaining || IsThunderstorm)
        {
            CoinRain = 0;
            return;
        }
        if (ticks <= 0f) return;
        float chance = 1f - Mathf.Pow(1f - 1f / 30f, ticks);
        float roll = CoinRainRollOverrideForTest >= 0f ? CoinRainRollOverrideForTest : GD.Randf();
        if (roll < chance)
            SpawnCoinRainDrop();
    }

    private int CountActiveWorldDrops()
    {
        var tree = GetTree();
        if (tree == null) return 0;
        int count = 0;
        foreach (Node node in tree.GetNodesInGroup("dropped_item"))
            if (node is Terraria3D.items.DroppedItem drop && GodotObject.IsInstanceValid(drop) &&
                !drop.IsQueuedForDeletion())
                count++;
        return count;
    }

    private void SpawnCoinRainDrop()
    {
        var main = MainScene;
        var player = main?.Player;
        var spawner = main?.SpawnManager;
        var terrain = main?.Terrain;
        if (main == null || player == null || !GodotObject.IsInstanceValid(player) ||
            spawner == null || terrain == null)
        {
            CoinRain = 0;
            return;
        }
        // Vanilla WorldGen.UpdateWorld coin rain placement: random world X, 50% relocated
        // within +-2400 px (150 tiles) of a player and clamped 50 tiles from world edges;
        // Y spans the top 5% of the world height (sky band) so coins fall from the sky.
        const int nearPlayerRadiusVoxels = 150; // 2400 px / 16
        const int edgeMarginVoxels = 50;
        int limitX = WorldPlan.IsBounded ? WorldPlan.BoundHalfX - edgeMarginVoxels : nearPlayerRadiusVoxels;
        int limitZ = WorldPlan.IsBounded ? WorldPlan.BoundHalfZ - edgeMarginVoxels : nearPlayerRadiusVoxels;
        Vector3 playerVoxel = terrain.ToLocal(player.GlobalPosition);
        int vx, vz;
        if (GD.Randf() < 0.5f)
        {
            vx = Mathf.RoundToInt(playerVoxel.X) + RollRange(-nearPlayerRadiusVoxels, nearPlayerRadiusVoxels + 1);
            vz = Mathf.RoundToInt(playerVoxel.Z) + RollRange(-nearPlayerRadiusVoxels, nearPlayerRadiusVoxels + 1);
            if (WorldPlan.IsBounded)
            {
                vx = Math.Clamp(vx, -limitX, limitX);
                vz = Math.Clamp(vz, -limitZ, limitZ);
            }
        }
        else if (WorldPlan.IsBounded)
        {
            vx = RollRange(-limitX, limitX + 1);
            vz = RollRange(-limitZ, limitZ + 1);
        }
        else
        {
            vx = Mathf.RoundToInt(playerVoxel.X) + RollRange(-nearPlayerRadiusVoxels, nearPlayerRadiusVoxels + 1);
            vz = Mathf.RoundToInt(playerVoxel.Z) + RollRange(-nearPlayerRadiusVoxels, nearPlayerRadiusVoxels + 1);
        }
        int worldSpanY = Mathf.Max(1, WorldPlan.SkyCeilingY - WorldPlan.MinWorldY);
        int skyBand = Mathf.Max(1, Mathf.RoundToInt(worldSpanY * 0.05f));
        int voxelY = WorldPlan.SkyCeilingY - RollRange(0, skyBand);
        // Vanilla WorldGen.UpdateWorld skips the spawn when Collision.SolidCollision(
        // position4, 32, 32) is true. 32 px = 2 tiles; in 3D map that 2D 2x2 tile
        // collision box to the 2x2x2 voxel block at the spawn point.
        using (var tool = terrain.GetVoxelTool())
        {
            if (tool != null)
            {
                tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
                for (int dx = 0; dx <= 1; dx++)
                {
                    for (int dy = 0; dy <= 1; dy++)
                    {
                        for (int dz = 0; dz <= 1; dz++)
                        {
                            if ((int)tool.GetVoxel(new Vector3I(vx + dx, voxelY + dy, vz + dz)) != 0)
                                return;
                        }
                    }
                }
            }
        }
        Vector3 pos = terrain.ToGlobal(new Vector3(vx + 0.5f, voxelY, vz + 0.5f));

        int type = 71; // CopperCoin
        int amount = RollRange(50, 100);
        int cost = amount;
        if (RollInt(3) == 0)
        {
            type = 72; // SilverCoin
            amount = RollRange(25, 100);
            cost = amount * 100;
        }
        if (RollInt(9) == 0)
        {
            type = 73; // GoldCoin
            amount = 1;
            cost = 10000;
        }
        string itemId = type switch
        {
            72 => "SilverCoin",
            73 => "GoldCoin",
            _ => "CopperCoin",
        };
        var drop = spawner.SpawnDroppedItem(itemId, amount, pos);
        if (drop == null)
        {
            CoinRain = 0;
            return;
        }
        CoinRainDropsSpawned++;
        if (CountActiveWorldDrops() >= 390)
        {
            CoinRain = 0;
            return;
        }
        CoinRain = Math.Max(0, CoinRain - cost);
    }

    private void UpdateShimmerAlpha(float ticks)
    {
        if (ticks <= 0f) return;
        // Vanilla SceneState.UpdateShimmer:
        // flag = ShimmerMonolithState==1 || ZoneShimmer || perspectivePlayer.shimmerMonolithShader
        //        || (perspectivePlayer.shimmering && UndergroundForShimmering)
        // if ShimmerMonolithState == 2 flag = false.
        // flag: shimmerAlpha MoveTowards 1 (+0.025/tick); at >=0.5 shimmerDarken +0.025/tick
        //       and brightenDelay = 4 ticks.
        // else: shimmerDarken -0.05/tick; delay decrements when darken==0; shimmerAlpha
        //       -0.05/tick only after delay reaches 0.
        int monolithState = EffectiveShimmerMonolithState;
        bool shimmering = SceneZoneShimmer ||
            (MainScene?.FluidSystem?.PlayerShimmering == true && UndergroundForShimmering) ||
            monolithState == 1;
        if (monolithState == 2) shimmering = false;
        if (shimmering)
        {
            ShimmerAlpha = Mathf.MoveToward(ShimmerAlpha, 1f, 0.025f * ticks);
            if (ShimmerAlpha >= 0.5f)
            {
                _shimmerDarken = Mathf.MoveToward(_shimmerDarken, 1f, 0.025f * ticks);
                _shimmerBrightenDelayTicks = 4f;
            }
            return;
        }
        _shimmerDarken = Mathf.MoveToward(_shimmerDarken, 0f, 0.05f * ticks);
        if (_shimmerDarken <= 0f)
            _shimmerBrightenDelayTicks = Mathf.MoveToward(
                _shimmerBrightenDelayTicks, 0f, ticks);
        if (_shimmerBrightenDelayTicks <= 0f)
            ShimmerAlpha = Mathf.MoveToward(ShimmerAlpha, 0f, 0.05f * ticks);
    }

    public void SetShimmerAlphaForTest(float alpha) =>
        ShimmerAlpha = Mathf.Clamp(alpha, 0f, 1f);
    public void AdvanceShimmerAlphaForTest(float seconds) =>
        UpdateShimmerAlpha(Mathf.Max(0f, seconds * 60f));
    public void ResetShimmerSceneStateForTest()
    {
        ShimmerAlpha = 0f;
        _shimmerDarken = 0f;
        _shimmerBrightenDelayTicks = 0f;
        ShimmerMonolithStateOverrideForTest = -1;
        ShimmerTileCountOverrideForTest = -1;
        DungeonTileCountOverrideForTest = -1;
    }

    /// <summary>
    /// Vanilla Main.updateCloudLayer: cloudBGActive counts down through negative idle
    /// delays and positive overcast durations; cloudBGAlpha eases toward 1 when active
    /// (+0.0005/tick) and toward 0 when idle. Random transitions use aggregated
    /// per-frame probabilities equivalent to the vanilla per-tick Next(...) checks.
    /// </summary>
    private void UpdateCloudBackground(float ticks)
    {
        if (ticks <= 0f) return;
        // Vanilla Main.DrawSurfaceBG only eases cloudBGAlpha while the surface background
        // is drawn (surface visible and not DrunkWorld); cloudBGActive still advances.
        bool updateAlpha = !WorldPlan.DrunkWorld &&
            (Cycle == null || Cycle.CurrentDepth == DepthLayer.Surface);
        // Vanilla Main.updateCloudLayer: num3 = Math.Max(1f, 1f + 4f * cloudAlpha).
        float factor = Mathf.Max(1f, 1f + 4f * CloudAlpha);
        if (_cloudBgActiveTicks > 0f)
        {
            if (_cloudBgActiveTicks > 1f)
                _cloudBgActiveTicks -= ticks / factor;
            if (_cloudBgActiveTicks < 1f)
                _cloudBgActiveTicks = 1f;
            if (_cloudBgActiveTicks <= 1f && GD.Randf() < ticks / (7200f * factor))
                _cloudBgActiveTicks = -GD.RandRange(CloudBgHourTicks * 4, CloudBgDayTicks * 4);
            if (updateAlpha)
                CloudBackgroundAlpha = Mathf.Clamp(CloudBackgroundAlpha + 0.0005f * ticks, 0f, 1f);
            return;
        }
        if (_cloudBgActiveTicks < 0f)
        {
            _cloudBgActiveTicks += ticks * factor;
            if (IsRaining) _cloudBgActiveTicks += ticks * 2f * factor;
            if (_cloudBgActiveTicks > 0f) _cloudBgActiveTicks = 0f;
        }
        if (_cloudBgActiveTicks == 0f)
        {
            float chance = ticks * factor / (CloudBgHourTicks * 12f);
            if (GD.Randf() < chance)
                _cloudBgActiveTicks = GD.RandRange(CloudBgHourTicks * 3, CloudBgDayTicks * 2);
            else if (IsThunderstorm)
                _cloudBgActiveTicks = GD.RandRange(CloudBgHourTicks, CloudBgHourTicks * 4);
        }
        if (updateAlpha)
            CloudBackgroundAlpha = Mathf.Clamp(CloudBackgroundAlpha - 0.0005f * ticks, 0f, 1f);
    }

    /// <summary>Deterministic test/showcase hook for cloudBGActive and cloudBGAlpha.</summary>
    public void SetCloudBackgroundForTest(float activeTicks, float alpha)
    {
        _cloudBgActiveTicks = activeTicks;
        CloudBackgroundAlpha = Mathf.Clamp(alpha, 0f, 1f);
    }

    private void ResetWindCounter(bool resetExtreme = false)
    {
        _windCounterTicks = RollRange(900, 2701);
        if (resetExtreme)
            _extremeWindCounterTicks = RollRange(10, 31);
    }

    private void AdvanceWindTargets(float ticks)
    {
        // Vanilla Main.UpdateWeather: wind target drift only while not LanternNight.LanternsUp.
        if (LanternNightActive) return;
        _windCounterTicks -= ticks;
        if (_windCounterTicks > 0f)
        {
            ClampWindTarget();
            return;
        }
        float previousSign = WindSpeedTarget < 0f ? -1f : 1f;
        if (RollInt(4) == 0)
            WindSpeedTarget += RollRange(-25, 26) * 0.001f;
        else if (RollInt(2) == 0)
            WindSpeedTarget += RollRange(-50, 51) * 0.001f;
        else
            WindSpeedTarget += RollRange(-100, 101) * 0.001f;
        bool hasStrongPlayer = HasPlayerWith120MaxLife();
        if (!hasStrongPlayer && Math.Abs(WindSpeedTarget) > 0.35f)
            WindSpeedTarget = 0.35f * Math.Sign(WindSpeedTarget);

        _extremeWindCounterTicks--;
        if (_extremeWindCounterTicks <= 0f)
        {
            ResetWindCounter(resetExtreme: true);
            if (RollInt(30) < 13)
            {
                if (RollInt(2) == 0)
                {
                    WindSpeedTarget = 0f;
                    _windCounterTicks = RollRange(7200, 28801);
                }
                else
                {
                    WindSpeedTarget = RollRange(-200, 201) * 0.001f;
                }
            }
            else if (RollInt(20) < 13)
            {
                WindSpeedTarget = RollRange(-400, 401) * 0.001f;
            }
            else
            {
                WindSpeedTarget = RollRange(-850, 851) * 0.001f;
            }
            if (!hasStrongPlayer && Math.Abs(WindSpeedTarget) > 0.35f)
                WindSpeedTarget = 0.35f * Math.Sign(WindSpeedTarget);
            if (Math.Abs(WindSpeedTarget) > 0.3f)
                _extremeWindCounterTicks += RollRange(5, 11);
            if (Math.Abs(WindSpeedTarget) > 0.5f)
                _extremeWindCounterTicks += RollRange(10, 21);
            if (Math.Abs(WindSpeedTarget) > 0.7f)
                _extremeWindCounterTicks += RollRange(15, 31);
        }
        else
        {
            ResetWindCounter();
        }
        if (RollInt(3) != 0 &&
            ((previousSign < 0f && WindSpeedTarget > 0f) ||
             (previousSign > 0f && WindSpeedTarget < 0f)))
            WindSpeedTarget *= -1f;
        ClampWindTarget();
        MarkWeatherSaveDirty();
    }

    private void ClampWindTarget()
    {
        WindSpeedTarget = Mathf.Clamp(WindSpeedTarget, -WindMaxAbs, WindMaxAbs);
    }

    private void UpdateWindCurrent(float ticks)
    {
        // Vanilla Main.UpdateWeather: windSpeedTarget * (1f + 5f/9f * maxRaining),
        // using the float Main.maxRaining value (not a boolean raining flag).
        float target = WindSpeedTarget * (1f + 5f / 9f * MaxRaining);
        float diff = target - WindSpeedCurrent;
        if (Mathf.Abs(diff) < 0.00001f)
        {
            WindSpeedCurrent = target;
            return;
        }
        float step = (WindSmoothingBasePerTick +
            Mathf.Abs(diff) * WindSmoothingDiffPerTick) * ticks;
        WindSpeedCurrent = Mathf.MoveToward(WindSpeedCurrent, target, step);
        WindSpeedCurrent = Mathf.Clamp(WindSpeedCurrent, -1.25f, 1.25f);
    }

    /// <summary>Vanilla Main.UpdateWeather numClouds/numCloudsTemp/weatherCounter simulation.</summary>
    private void UpdateWeatherClouds(float ticks)
    {
        int steps = Mathf.Clamp((int)Mathf.Round(ticks), 0, 240);
        for (int i = 0; i < steps; i++)
        {
            if (RollInt(60) == 0)
                _numCloudsTemp += RollRange(-1, 2);
            if (RollRange(0, 1000) < 50f * CloudBackgroundAlpha)
                _numCloudsTemp++;
            if (RollRange(0, 1300) < 25f * (1f - CloudBackgroundAlpha))
                _numCloudsTemp--;
            if (RollRange(0, 1000) < 200f * CloudAlpha && _numCloudsTemp < 100)
                _numCloudsTemp++;
            if (RollRange(0, 1000) < 50f * CloudAlpha)
                _numCloudsTemp++;
            if (_numCloudsTemp > 66 && RollInt(100) == 0)
                _numCloudsTemp -= RollRange(1, 3);
            if (_numCloudsTemp < 50 && RollInt(100) == 0)
                _numCloudsTemp += RollRange(1, 3);
            if (_cloudBgActiveTicks <= 0f && _numCloudsTemp > 100 && CloudAlpha == 0f)
                _numCloudsTemp = 100;
            if (_numCloudsTemp < -20)
                _numCloudsTemp = -20;
            if (CloudAlpha > 0f && NumClouds < 200f * CloudAlpha)
            {
                while (NumClouds < 200f * CloudAlpha)
                {
                    NumClouds += RollInt(30);
                    if (NumClouds > 200) NumClouds = 200;
                    if (_numCloudsTemp < NumClouds) _numCloudsTemp = NumClouds;
                }
            }
            _weatherCounter--;
            if (_weatherCounter > 0) continue;
            if (RollInt(2) == 0)
            {
                if (RollInt(2) == 0)
                    _numCloudsTemp += RollRange(0, 250);
                else
                    _numCloudsTemp += RollRange(0, 100);
            }
            if (_numCloudsTemp < 0) _numCloudsTemp = 0;
            if (_numCloudsTemp > 200) _numCloudsTemp = 200;
            NumClouds = _numCloudsTemp;
            _weatherCounter = RollRange(3600, 10800);
        }
    }

    private void UpdateSandstorm(float ticks, bool automatic)
    {
        if (SandstormHappening)
        {
            if (_sandstormTimeLeftTicks > 86400f)
                _sandstormTimeLeftTicks = 0f;
            _sandstormTimeLeftTicks -= ticks;
            if (!HasSufficientSandstormWind())
                _sandstormTimeLeftTicks -= 15f * ticks;
            if (WindSpeedCurrent == 0f)
                _sandstormTimeLeftTicks = 0f;
            if (_sandstormTimeLeftTicks <= 0f)
                StopSandstorm();
        }
        else if (automatic && HasSufficientSandstormWind())
        {
            float denominator = MainScene?.Persistence?.IsHardmode == true
                ? 21600f * 2f : 21600f * 3f;
            float chance = 1f - Mathf.Pow(1f - 1f / denominator, ticks);
            if (chance > 0f && GD.Randf() < chance)
                StartSandstorm();
        }

        // Vanilla Sandstorm.UpdateTime: if (Main.rand.Next(18000) == 0)
        // ChangeSeverityIntentions(); probability aggregated over delta ticks.
        if (ticks > 0f)
        {
            float severityChance = 1f - Mathf.Pow(1f - 1f / 18000f, ticks);
            float severityRoll = SandstormSeverityRollOverrideForTest >= 0f
                ? SandstormSeverityRollOverrideForTest : GD.Randf();
            if (severityChance > 0f && severityRoll < severityChance)
                ChangeSandstormSeverityIntentions();
        }
        if (float.IsNaN(SandstormSeverity)) SandstormSeverity = 0f;
        if (float.IsNaN(SandstormIntendedSeverity)) SandstormIntendedSeverity = 0f;
        // Vanilla Sandstorm.UpdateSeverity: step 0.003 toward intended, clamp 0..1,
        // then snap when the sign flips (never exceed 1 even if IntendedSeverity > 1).
        int dir = Math.Sign(SandstormIntendedSeverity - SandstormSeverity);
        SandstormSeverity = Mathf.Clamp(
            SandstormSeverity + SandstormSeverityStepPerTick * dir * ticks, 0f, 1f);
        int dirAfter = Math.Sign(SandstormIntendedSeverity - SandstormSeverity);
        if (dir != dirAfter)
            SandstormSeverity = SandstormIntendedSeverity;
    }

    private void ComputeLightningRollInterval(out int minInt, out int maxInt)
    {
        float minTicks = 600f;
        float maxTicks = 1600f;
        float maxRaining = MaxRaining;
        if (maxRaining > 0.8f) { minTicks *= 0.6f; maxTicks *= 0.8f; }
        if (maxRaining > 0.7f) { minTicks *= 0.7f; maxTicks *= 0.9f; }
        if (maxRaining > 0.6f) { minTicks *= 0.8f; maxTicks *= 0.95f; }
        float absWind = Math.Abs(WindSpeedTarget);
        if (absWind > 0.7f) { minTicks *= 0.6f; maxTicks *= 0.8f; }
        if (absWind > 0.6f) { minTicks *= 0.7f; maxTicks *= 0.9f; }
        if (absWind > 0.5f) { minTicks *= 0.8f; maxTicks *= 0.95f; }
        minInt = Math.Max(1, (int)minTicks);
        maxInt = Math.Max(minInt + 1, (int)maxTicks);
    }

    private int ComputeLightningChanceDenominator(float roll)
    {
        // Vanilla Main.UpdateWeather: num5 uses Main.maxRaining, not cloudAlpha.
        roll *= (1f - MaxRaining + 1f) / 2f;
        roll *= (1f - WindSpeedTarget + 1f) / 2f;
        return Math.Max(1, (int)roll);
    }

    public int ComputeLightningMinRollForTest()
    {
        ComputeLightningRollInterval(out int minInt, out _);
        return minInt;
    }

    public int ComputeLightningMaxRollForTest()
    {
        ComputeLightningRollInterval(out _, out int maxInt);
        return maxInt;
    }

    public int ComputeLightningChanceDenominatorForTest(float roll) =>
        ComputeLightningChanceDenominator(roll);

    /// <summary>
    /// Vanilla Main.UpdateWeather background lightning gate:
    /// TileCenter.Y &lt; rockLayer &amp;&amp; atmo == 1f &amp;&amp; !remixWorld.
    /// 3D mapping: local Y above the terrain rock layer depth and below the sky
    /// altitude where Main.UpdateAtmosphereTransparencyToSkyColor reaches 1.
    /// </summary>
    /// <summary>
    /// Vanilla UpdateAtmosphereTransparencyToSkyColor: atmo reaches 1 when the tile row
    /// from the sky top reaches 65 + 10*num + worldSurface/5. 3D maps each column's
    /// actual surface height through the vanilla maxTilesY row scale.
    /// </summary>
    private static float VanillaAtmoNum()
    {
        float num = WeatherPlaneMapping.VanillaMaxTilesX() / 4200f;
        return num * num;
    }

    private float BackgroundLightningThresholdRow =>
        65f + 10f * VanillaAtmoNum() + GlobalWorldSurfaceRow / 5f;
    private float BackgroundLightningMaxLocalY =>
        LocalYAtWorldRow(BackgroundLightningThresholdRow);

    public bool CanScheduleBackgroundLightningAtPlayer()
    {
        if (WorldPlan.RemixTerrainActive) return false;
        var main = MainScene;
        var terrain = main?.Terrain;
        var player = main?.Player;
        if (terrain == null || player == null || !GodotObject.IsInstanceValid(player))
            return Cycle == null || Cycle.CurrentDepth <= DepthLayer.Underground;
        Vector3 local = terrain.ToLocal(player.GlobalPosition);
        int vx = Mathf.FloorToInt(local.X);
        int vz = Mathf.FloorToInt(local.Z);
        int surface = BiomeDetector.GetPlayableSurfaceHeight(vx, vz);
        // TileCenter.Y < rockLayer -> localY above the rock-layer boundary.
        int rockDepth = WorldFeatures.GetRockLayerDepth(vx, vz);
        if (local.Y <= surface - rockDepth) return false;
        // atmo == 1f uses global TerrainPass worldSurface row shared with rain.
        return local.Y <= BackgroundLightningMaxLocalY;
    }

    public bool CanScheduleBackgroundLightningForTest() =>
        CanScheduleBackgroundLightningAtPlayer();
    public int SkyCeilingYForTest => WorldPlan.SkyCeilingY;
    public int MinWorldYForTest => WorldPlan.MinWorldY;
    public float BackgroundLightningAtmoNumForTest() => VanillaAtmoNum();
    public float BackgroundLightningThresholdRowForTest() =>
        BackgroundLightningThresholdRow;
    public int SurfaceHeightAtColumnForTest(int x, int z) =>
        BiomeDetector.GetPlayableSurfaceHeight(x, z);
    public float BackgroundLightningMaxLocalYForTest() =>
        BackgroundLightningMaxLocalY;

    private void TryScheduleLightning(float ticks)
    {
        if (ticks <= 0f || _lightningSpeed > 0f || LightningFlash > 0f || _thunderDelayTicks > 0f)
            return;
        if (!CanScheduleBackgroundLightningAtPlayer()) return;
        if (ShimmerAlpha > 0f) return;
        if (IsThunderstorm)
        {
            ComputeLightningRollInterval(out int minInt, out int maxInt);
            float roll = RollRange(minInt, maxInt);
            int chanceDenominator = ComputeLightningChanceDenominator(roll);
            if (GD.Randf() < ticks / chanceDenominator)
                TriggerLightning(instant: false, skipSound: false);
        }
        else if (MainScene?.Graveyard?.VisualIntensity >= 0.9f)
        {
            // Vanilla Main.UpdateWeather graveyard lightning: rand.Next(120) == 0.
            if (GD.Randf() < ticks / 120f)
                TriggerLightning(instant: false, skipSound: false);
        }
    }

    private void TriggerLightning(bool instant, bool skipSound)
    {
        // Vanilla Main.NewLightning: FlashyEffectsWorld && !(shimmerAlpha > 0f).
        if (!GameSettings.FlashyEffectsWorld || ShimmerAlpha > 0f) return;
        LightningTriggerCount++;
        if (RollInt(3) == 0)
            _thunderDelayTicks = RollRange(1, 31);
        else if (RollInt(2) == 0)
            _thunderDelayTicks = RollRange(31, 121);
        else
            _thunderDelayTicks = RollRange(11, 61);
        _thunderDistance = _thunderDelayTicks;
        _lightningDecay = 0.008f + GD.Randf() * 0.05f;
        _lightningSpeed = 0.05f + GD.Randf() * 0.05f;
        _thunderSkipSound = skipSound;
        if (instant)
        {
            _lightningSpeed = 0.2f;
            _thunderDelayTicks = 1f;
            _thunderDistance = 0f;
        }
        LightningBoltVisible = true;
    }

    public void TriggerLightningForTest(bool instant = true)
    {
        TriggerLightning(instant, skipSound: false);
    }

    private void UpdateWeatherVisuals(float dt)
    {
        if (_weatherOverlay == null) return;
        UpdateAutoGfxQuality(dt);
        UpdateBackgroundStyle(dt * 60f);
        UpdateBlizzardState(dt);
        UpdateWindyDayState();
        UpdateBlizzardAudio(dt);
        float ticks = dt * 60f;
        MainScene?.Player?.UpdateLadyBugLuckTime(Mathf.RoundToInt(ticks));
        UpdateShimmerAlpha(ticks);
        if (_lightningSpeed > 0f)
        {
            LightningFlash += _lightningSpeed * ticks;
            if (LightningFlash >= 1f)
            {
                LightningFlash = 1f;
                _lightningSpeed = 0f;
            }
        }
        else if (LightningFlash > 0f)
        {
            LightningFlash -= _lightningDecay * ticks;
            if (LightningFlash <= 0f)
            {
                LightningFlash = 0f;
                LightningBoltVisible = false;
            }
        }
        if (_thunderDelayTicks > 0f)
        {
            _thunderDelayTicks -= ticks;
            if (_thunderDelayTicks <= 0f)
            {
                _thunderDelayTicks = 0f;
                if (!_thunderSkipSound)
                {
                    // Vanilla Main.UpdateWeather background thunder: center = player tile center,
                    // center.X += thunderDistance * 15 px * random sign, clamped near worldSurface.
                    var main = MainScene;
                    var terrain = main?.Terrain;
                    var player = main?.Player;
                    Vector3 cueWorld = player != null ? player.GlobalPosition : Vector3.Zero;
                    if (terrain != null && player != null)
                    {
                        Vector3 local = terrain.ToLocal(player.GlobalPosition);
                        float offsetCells = _thunderDistance * 15f / 16f *
                            (RollInt(2) == 0 ? -1f : 1f);
                        // Vanilla: int num2 = (int)(worldSurface * 16.0) - 500;
                        // if (center.Y > num2) center.Y = num2; (500 px = 31.25 tiles
                        // above global worldSurface; 3D local Y grows upward).
                        float worldSurfaceLocalY =
                            LocalYAtWorldRow(GlobalWorldSurfaceRow);
                        float cueY = Mathf.Max(local.Y, worldSurfaceLocalY + 500f / 16f);
                        cueWorld = terrain.ToGlobal(new Vector3(
                            local.X + offsetCells, cueY, local.Z));
                    }
                    LastThunderCueWorldPosition = cueWorld;
                    SoundManager.Instance?.PlayLegacyWithRoll(43, 1, cueWorld, 1f, 0f, 0f, null);
                    ThunderSoundCueCount++;
                }
                _thunderSkipSound = false;
            }
        }
        UpdateStormLightningStrikes(dt);
        AdvanceOutsideWeatherEffectIntensity(dt * 60f);
        _weatherOverlay.Size = GetViewport().GetVisibleRect().Size;
        _weatherOverlay.Tick(dt);
    }
}

/// <summary>Serializable weather state matching the relevant vanilla WorldFile fields.</summary>
public sealed class WeatherSaveData
{
    public bool Raining { get; set; }
    public int RainTime { get; set; }
    public float MaxRaining { get; set; }
    public int NumClouds { get; set; } = 100;
    public float WindSpeedTarget { get; set; }
    public float CloudBgActiveTicks { get; set; }
    public bool SandstormHappening { get; set; }
    public int SandstormTimeLeft { get; set; }
    public float SandstormSeverity { get; set; }
    public float SandstormIntendedSeverity { get; set; }
    public int CoinRain { get; set; }
    public bool SlimeRainActive { get; set; }
    public float SlimeRainTimeLeft { get; set; }
    public float SlimeRainCooldown { get; set; }
}
