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
    public int LightningTriggerCount { get; private set; }
    public int WeatherParticleCount => _weatherOverlay?.ActiveParticleCount ?? 0;
    public bool WeatherOverlayVisible => _weatherOverlay != null && _weatherOverlay.IsVisibleInTree();
    public bool BlizzardActive { get; private set; }
    public bool IsThunderstorm => _stormMusic && !BlizzardActive;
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
    public int ActiveVisibleRainDropCount
    {
        get
        {
            int count = 0;
            foreach (var drop in _rainDrops)
                if (drop.Visible) count++;
            return count;
        }
    }
    public int ActiveRainSplashCount
    {
        get
        {
            int count = 0;
            foreach (float life in _rainSplashLife)
                if (life > 0f) count++;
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
    /// <summary>Vanilla SceneState.outsideWeatherEffectIntensity (0 inside backwall .. 1 outside).</summary>
    public float OutsideWeatherEffectIntensity { get; private set; } = 1f;
    public bool PlayerBehindBackwall => _playerBehindBackwall;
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
    private float _sandstormSeverityEventTicks;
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

    /// <summary>Vanilla SceneMetrics.ZoneSandstorm = ZoneDesert && SurfaceAtmospherics && Sandstorm.Happening.</summary>
    public bool SandstormZoneVisible =>
        _sandstormZoneForcedForTest ||
        (SandstormHappening && _playerInDesertBiome &&
            (Cycle == null || Cycle.CurrentDepth == DepthLayer.Surface));

    private CanvasLayer _weatherCanvas = null!;
    private WeatherOverlay _weatherOverlay = null!;
    private bool _weatherSaveDirty;
    public int WeatherSaveWriteCount { get; private set; }
    public int WeatherSaveLoadCount { get; private set; }
    private readonly List<MeshInstance3D> _rainSplashes = new();
    private readonly List<float> _rainSplashLife = new();
    private float[] _rainGroundY = [];
    private int _rainSplashCursor;
    private float _rainSnowCoverage;
    private int _playerSnowTileCount;
    private int _playerDesertSandTileCount;
    private int _playerSandstormYellowTileCount;
    private int _playerSandstormPurpleTileCount;
    private int _playerSandstormCrimsonTileCount;
    private int _playerSandstormHallowTileCount;
    private bool _playerBehindBackwall;
    private float _outsideWeatherEffectIntensityBackingValue = 1.1f;
    private static readonly Vector3I[] WallFaceNormals =
        [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];
    /// <summary>Vanilla Rain.NewRain snow coverage fraction (0..1) around the player.</summary>
    public float RainSnowCoverage => _rainSnowCoverage;
    public int PlayerSnowTileCount => _playerSnowTileCount;
    public int PlayerDesertSandTileCount => _playerDesertSandTileCount;
    // Vanilla Sandstorm.EmitDust palette tile groups:
    // 53/396/397, 112/400/398, 234/401/399, 116/403/402.
    public int PlayerSandstormYellowTileCount => _playerSandstormYellowTileCount;
    public int PlayerSandstormPurpleTileCount => _playerSandstormPurpleTileCount;
    public int PlayerSandstormCrimsonTileCount => _playerSandstormCrimsonTileCount;
    public int PlayerSandstormHallowTileCount => _playerSandstormHallowTileCount;
    public int PickSandstormPaletteIndexForTest(int roll) =>
        _weatherOverlay?.PickSandstormPaletteIndex(roll) ?? 0;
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
        _rainGroundY = new float[Math.Max(1, _rainDrops.Count)];
        for (int i = 0; i < _rainGroundY.Length; i++)
            _rainGroundY[i] = float.NaN;
        var mesh = new BoxMesh { Size = new Vector3(0.10f, 0.015f, 0.10f) };
        var mat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.72f, 0.86f, 1f, 0.78f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        };
        for (int i = 0; i < splashPoolSize; i++)
        {
            var splash = new MeshInstance3D
            {
                Name = $"RainSplash{i}",
                Mesh = mesh,
                MaterialOverride = mat,
                Visible = false,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            };
            AddChild(splash);
            _rainSplashes.Add(splash);
            _rainSplashLife.Add(0f);
        }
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
        player.VolumeLinear = volume;
        if (!_weatherAudioEnabled) return;
        if (volume > 0.0005f)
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

    private void ChangeSandstormSeverityIntentions()
    {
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
        ChangeRain(instant: true);
        NumClouds = 200;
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

    private const int RainDropPoolSize = 160;

    private float ComputeRainGroundLocalY(float localX, float localZ)
    {
        var terrain = MainScene?.Terrain;
        if (terrain == null || _rainContainer == null) return -2f;
        Vector3 world = _rainContainer.GlobalPosition + new Vector3(localX, 0f, localZ);
        Vector3 voxel = terrain.ToLocal(world);
        int vx = Mathf.FloorToInt(voxel.X), vz = Mathf.FloorToInt(voxel.Z);
        int surface = BiomeDetector.GetPlayableSurfaceHeight(vx, vz);
        Vector3 groundWorld = terrain.ToGlobal(new Vector3(vx + 0.5f, surface + 1, vz + 0.5f));
        float localY = groundWorld.Y - _rainContainer.GlobalPosition.Y;
        if (float.IsNaN(localY)) return -2f;
        return Mathf.Clamp(localY, -6f, 9f);
    }

    private void ResetRainDrop(int index, MeshInstance3D drop)
    {
        if (_rainGroundY.Length <= index)
        {
            var resized = new float[index + 1];
            for (int i = 0; i < resized.Length; i++)
                resized[i] = i < _rainGroundY.Length ? _rainGroundY[i] : float.NaN;
            _rainGroundY = resized;
        }
        float x = (float)GD.RandRange(-14, 14);
        float z = (float)GD.RandRange(-14, 14);
        float groundY = ComputeRainGroundLocalY(x, z);
        _rainGroundY[index] = groundY;
        float top = (float)GD.RandRange(12f, 18f);
        if (top < groundY + 8f) top = Mathf.Min(30f, groundY + 8f + (float)GD.RandRange(0f, 4f));
        drop.Position = new Vector3(x, top, z);
    }

    private void SpawnRainSplash(Vector3 worldPosition)
    {
        if (_rainSplashes.Count == 0) return;
        int index = _rainSplashCursor;
        _rainSplashCursor = (_rainSplashCursor + 1) % _rainSplashes.Count;
        var splash = _rainSplashes[index];
        splash.GlobalPosition = worldPosition;
        splash.Scale = Vector3.One;
        splash.Visible = true;
        _rainSplashLife[index] = 0.22f;
        RainSplashSpawnCount++;
    }

    private void UpdateRainSplashes(float dt)
    {
        for (int i = 0; i < _rainSplashes.Count; i++)
        {
            if (_rainSplashLife[i] <= 0f) continue;
            _rainSplashLife[i] -= dt;
            var splash = _rainSplashes[i];
            if (_rainSplashLife[i] <= 0f)
            {
                splash.Visible = false;
                continue;
            }
            float t = 1f - _rainSplashLife[i] / 0.22f;
            float s = 1f + t * 1.8f;
            splash.Scale = new Vector3(s, 1f + t * 0.6f, s);
            splash.GlobalPosition += Vector3.Up * (dt * 0.18f);
        }
    }

    /// <summary>
    /// Vanilla SceneMetrics zone scan approximation: copies a 33x19x33 VoxelBuffer around
    /// the player (20691 voxels matching ZoneScanSize 169x124=20956 area) and tallies
    /// SceneMetrics-affiliated Snow/Ice and Desert sand tiles.
    /// </summary>
    private void ScanSceneTileMetrics(Node3D player)
    {
        _playerSnowTileCount = 0;
        _playerDesertSandTileCount = 0;
        _playerSandstormYellowTileCount = 0;
        _playerSandstormPurpleTileCount = 0;
        _playerSandstormCrimsonTileCount = 0;
        _playerSandstormHallowTileCount = 0;
        _rainSnowCoverage = 0f;
        var terrain = MainScene?.Terrain;
        if (terrain == null || player == null || !GodotObject.IsInstanceValid(player)) return;
        Vector3 local = terrain.ToLocal(player.GlobalPosition);
        var center = new Vector3I(
            Mathf.RoundToInt(local.X), Mathf.RoundToInt(local.Y), Mathf.RoundToInt(local.Z));
        const int radiusXZ = 16;
        const int radiusY = 9;
        using var tool = terrain.GetVoxelTool();
        if (tool == null) return;
        tool.Channel = (int)VoxelBuffer.ChannelId.ChannelType;
        var size = new Vector3I(radiusXZ * 2 + 1, radiusY * 2 + 1, radiusXZ * 2 + 1);
        var origin = center - new Vector3I(radiusXZ, radiusY, radiusXZ);
        using var buffer = new VoxelBuffer();
        buffer.Create(size.X, size.Y, size.Z);
        tool.Copy(origin, buffer, 1, withMetadata: false);
        var counts = BiomeDetector.CountZoneBlocks(buffer);
        _playerSnowTileCount = counts.GetValueOrDefault("Snow", 0);
        _playerDesertSandTileCount = counts.GetValueOrDefault("Desert", 0);
        CountSandstormPaletteTiles(buffer);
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

    private void TallySandstormPaletteModel(int modelIndex)
    {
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

    /// <summary>
    /// Vanilla Rain.cs adaptation: drop count scales with cloudAlpha and
    /// (1 - snowCoverage^2) (Rain.NewRain), fall vector (windSpeedCurrent * 18, 14)
    /// per tick -> slanted 3D streaks around the player. Drops collide with the terrain
    /// surface column and emit Dust water splashes.
    /// </summary>
    private void UpdateRainVisuals(float dt, Node3D player)
    {
        if (_rainContainer == null) return;
        UpdateRainSplashes(dt);
        // Vanilla SceneMetrics: ZoneSandstorm clears ZoneRain; underground/cavern rain
        // is blocked by the ceiling/solid tiles above so it never reaches the camera.
        bool surface = Cycle == null || Cycle.CurrentDepth == DepthLayer.Surface;
        float snowCoverage = SnowCoverageOverrideForTest >= 0f
            ? Mathf.Clamp(SnowCoverageOverrideForTest, 0f, 1f)
            : _rainSnowCoverage;
        // SetBlizzardForTest forces a full snow-biome blizzard for showcases/tests.
        if (_blizzardForcedForTest) snowCoverage = 1f;
        // Vanilla Rain.NewRain: num5 = clamp(SnowTileCount / SnowTileThreshold)^2;
        // num2 *= (1 - num5). In 3D, sample snow-biome columns around the player.
        float snowFactor = snowCoverage * snowCoverage;
        int activeCount = Mathf.Clamp(
            Mathf.RoundToInt(RainDropPoolSize * Mathf.Clamp(CloudAlpha, 0f, 1f) *
                (1f - snowFactor)),
            0, RainDropPoolSize);
        bool active = CloudAlpha > 0.001f && surface && activeCount > 0 &&
            !(SandstormHappening && SandstormZoneVisible);
        _rainContainer.Visible = active;
        if (!active)
        {
            foreach (var drop in _rainDrops)
                drop.Visible = false;
            return;
        }
        _rainContainer.GlobalPosition = player.GlobalPosition + Vector3.Up * 2f;
        float fallSpeed = 24f;
        float horizontalSpeed = WindSpeedCurrent * 18f / 14f * fallSpeed;
        float tilt = Mathf.Atan2(horizontalSpeed, fallSpeed);
        for (int i = 0; i < _rainDrops.Count; i++)
        {
            var drop = _rainDrops[i];
            bool show = i < activeCount;
            drop.Visible = show;
            if (!show) continue;
            if (_rainGroundY.Length <= i || float.IsNaN(_rainGroundY[i]))
                ResetRainDrop(i, drop);
            var p = drop.Position;
            p.X += horizontalSpeed * dt;
            p.Y -= fallSpeed * dt;
            float groundY = _rainGroundY[i];
            bool leftRange = Mathf.Abs(p.X) > 20f || p.Y < -8f;
            bool hitGround = p.Y <= groundY;
            if (hitGround && !leftRange)
            {
                SpawnRainSplash(_rainContainer.GlobalPosition +
                    new Vector3(p.X, groundY + 0.02f, p.Z));
            }
            if (hitGround || leftRange)
            {
                ResetRainDrop(i, drop);
                p = drop.Position;
            }
            drop.Position = p;
            drop.Rotation = new Vector3(0f, 0f, tilt);
            drop.Scale = new Vector3(1f, 0.65f + 0.75f * CloudAlpha, 1f);
        }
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
                _playerSandstormYellowTileCount = 0;
                _playerSandstormPurpleTileCount = 0;
                _playerSandstormCrimsonTileCount = 0;
                _playerSandstormHallowTileCount = 0;
                _playerBehindBackwall = false;
                _rainSnowCoverage = 0f;
            }
            _playerInSnowBiome = _playerSnowTileCount >= SnowTileThreshold;
            _playerInDesertBiome = _playerDesertSandTileCount >= DesertTileThreshold;
        }
        BlizzardActive = IsRaining && (_blizzardForcedForTest || _playerInSnowBiome) &&
            !SandstormHappening;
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
        // Vanilla SceneState.UpdateShimmer flag: player shimmering, ZoneShimmer/Aether,
        // or shimmer monolith; move 0.025/tick toward 1, 0.05/tick toward 0.
        bool shimmering = MainScene?.FluidSystem?.PlayerShimmering == true ||
            MainScene?.DayCycleNode?.ActiveVisualBiome is "Aether" or "Shimmer";
        float rate = shimmering ? 0.025f : 0.05f;
        ShimmerAlpha = Mathf.MoveToward(ShimmerAlpha, shimmering ? 1f : 0f, rate * ticks);
    }

    public void SetShimmerAlphaForTest(float alpha) =>
        ShimmerAlpha = Mathf.Clamp(alpha, 0f, 1f);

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
        float maxRaining = IsRaining ? 1f : 0f;
        float target = WindSpeedTarget * (1f + 5f / 9f * maxRaining);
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

        _sandstormSeverityEventTicks += ticks;
        if (_sandstormSeverityEventTicks >= 18000f)
        {
            _sandstormSeverityEventTicks %= 18000f;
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

    private void TryScheduleLightning(float ticks)
    {
        if (ticks <= 0f || _lightningSpeed > 0f || LightningFlash > 0f || _thunderDelayTicks > 0f)
            return;
        if (WorldPlan.RemixTerrainActive) return;
        // Vanilla: TileCenter.Y < rockLayer && atmo == 1f. rockLayer is the
        // Underground/Cavern boundary; atmo == 1 only near the surface layer.
        if (Cycle != null)
        {
            if (Cycle.CurrentDepth > DepthLayer.Underground) return;
            if (Cycle.CurrentDepth != DepthLayer.Surface) return;
        }
        if (ShimmerAlpha > 0f) return;
        if (IsThunderstorm)
        {
            float minTicks = 600f;
            float maxTicks = 1600f;
            if (CloudAlpha > 0.8f) { minTicks *= 0.6f; maxTicks *= 0.8f; }
            if (CloudAlpha > 0.7f) { minTicks *= 0.7f; maxTicks *= 0.9f; }
            if (CloudAlpha > 0.6f) { minTicks *= 0.8f; maxTicks *= 0.95f; }
            float absWind = Math.Abs(WindSpeedTarget);
            if (absWind > 0.7f) { minTicks *= 0.6f; maxTicks *= 0.8f; }
            if (absWind > 0.6f) { minTicks *= 0.7f; maxTicks *= 0.9f; }
            if (absWind > 0.5f) { minTicks *= 0.8f; maxTicks *= 0.95f; }
            int minInt = Math.Max(1, (int)minTicks);
            int maxInt = Math.Max(minInt + 1, (int)maxTicks);
            float roll = RollRange(minInt, maxInt);
            roll *= (1f - CloudAlpha + 1f) / 2f;
            roll *= (1f - WindSpeedTarget + 1f) / 2f;
            int chanceDenominator = Math.Max(1, (int)roll);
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
                    string sound = $"Thunder_{GD.RandRange(0, 5)}";
                    SoundManager.Play(sound, -2f, 0f);
                    ThunderSoundCueCount++;
                }
                _thunderSkipSound = false;
            }
        }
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

/// <summary>Screen-space 2D weather overlay below the HUD using the vanilla Dust.png atlas.</summary>
public partial class WeatherOverlay : Control
{
    public WorldEventManager? Manager { get; set; }
    public int ActiveParticleCount => _particles.Count;
    public int SkySlimeCount => _skySlimes.Count;
    public bool SlimeSkyVisible => _skySlimes.Count > 0;
    public int PartyBalloonCount => _partyBalloons.Count;
    public float EclipseOverlayAlpha { get; private set; }
    public float BloodMoonOverlayAlpha { get; private set; }
    public float BlackoutOverlayAlpha { get; private set; }
    public float BlizzardOverlayStrength { get; private set; }
    public float BlizzardSkyOpacity { get; private set; }
    public float SandstormSkyOpacity { get; private set; }
    public float SandstormOverlayStrength { get; private set; }
    public int SandstormDustTargetCount { get; private set; }
    public bool StormNoiseFilterVisible => _stormNoiseRect?.Visible == true;
    public float StormNoiseFilterOpacity { get; private set; }
    public float StormNoiseOverlayOpacity { get; private set; }
    public float StormNoiseFilterIntensity { get; private set; }
    public Vector2 StormNoiseFilterPosition { get; private set; }
    public Vector2 StormNoiseFilterDirection { get; private set; }
    public Vector2 StormNoiseFilterImageSize { get; private set; } = new(256f, 256f);
    /// <summary>uTargetPosition after ScreenShaderData.Apply subtracts offScreenRange 192.</summary>
    public Vector2 StormNoiseFilterTargetPosition { get; private set; }
    /// <summary>uScreenPosition after ScreenShaderData.Apply subtracts offScreenRange 192.</summary>
    public Vector2 StormNoiseFilterScreenPosition { get; private set; }
    public float StormNoiseFilterSwirlFrequency { get; private set; } = SandstormSwirlFrequency;
    public float StormNoiseFilterDirectionScale { get; private set; } = SandstormDirectionScale;
    public float StormNoiseFilterColorBoost { get; private set; } = SandstormForegroundColorBoost;
    public float StormNoiseFilterFeather { get; private set; } = SandstormForegroundFeather;
    public float StormNoiseFilterVignetteOffset { get; private set; } = SandstormVignetteRadiusOffset;
    public bool HasBlackoutPostProcess => BlackoutOverlayAlpha > 0.001f;

    // Exact ScreenShader.fx ps_2_0 preshader + def constants for vanilla
    // FilterSandstormForeground/Background and FilterBlizzardForeground/Background.
    public const float VanillaOffScreenRange = 192f;
    public const float SandstormSwirlFrequency = 0.407436669f;
    public const float BlizzardSwirlFrequency = 0.814873338f;
    public const float SandstormDirectionScale = 0.01f;
    public const float BlizzardDirectionScale = 0.06f;
    public const float SandstormForegroundColorBoost = 1.2f;
    public const float BlizzardForegroundColorBoost = 1.2f;
    public const float SandstormForegroundFeather = 0.4f;
    public const float BlizzardForegroundFeather = 0.6f;
    public const float SandstormVignetteRadiusOffset = 0f;
    public const float BlizzardVignetteRadiusOffset = 0f;
    public const float SandstormBackgroundColorBoost = 1.4f;
    public const float BlizzardBackgroundColorBoost = 1.2f;
    public const float SandstormBackgroundOpacityScale = 0.2f;
    public const float BlizzardBackgroundOpacityScale = 0.6f;

    private sealed class WeatherParticle
    {
        public int DustId;
        public int Sub;
        public int Kind; // 0 = sandstorm dust, 1 = windy dust/leaves
        public Vector2 Position;
        public Vector2 Velocity;
        public float Scale;
        public float Alpha;
        public Color Tint;
    }

    private sealed class SkySlime
    {
        public int Variant;
        public Vector2 Position;
        public float Speed;
        public float Scale;
        public float FrameTime;
    }

    private sealed class PartyBalloon
    {
        public int Variant;
        public Vector2 Position;
        public float Speed;
        public float Scale;
        public float FrameTime;
    }

    private const int SkySlimeTargetCount = 24;
    private const int PartyBalloonTargetCount = 18;
    private readonly List<WeatherParticle> _particles = new();
    private readonly List<SkySlime> _skySlimes = new();
    private readonly List<PartyBalloon> _partyBalloons = new();
    private readonly Texture2D?[] _slimeTextures = new Texture2D?[4];
    private readonly Texture2D?[] _partyTextures = new Texture2D?[3];
    private Texture2D? _dust;
    private ColorRect? _stormNoiseRect;
    private ShaderMaterial? _stormNoiseMaterial;
    private Vector2 _sandstormNoisePosition;
    private Vector2 _blizzardNoisePosition;
    private float _blizzardNoiseWindSpeed = 0.1f;
    private int _stormNoiseTextureWidth = 256;
    private int _stormNoiseTextureHeight = 256;
    private GradientTexture2D? _blackoutVignette;
    private float _mistPhase;
    private float _spawnAccumulator;
    private float _windPhase;
    private bool _hadVisuals;
    private int _boltSeed = 17;

    private static readonly Color[] SandstormPalette =
    [
        new(200f / 255f, 160f / 255f, 20f / 255f, 180f / 255f),
        new(103f / 255f, 98f / 255f, 122f / 255f, 180f / 255f),
        new(135f / 255f, 43f / 255f, 34f / 255f, 180f / 255f),
        new(213f / 255f, 196f / 255f, 197f / 255f, 180f / 255f),
    ];

    public override void _Ready()
    {
        base._Ready();
        _dust = LocalAssets.Image("Dust");
        for (int i = 0; i < _slimeTextures.Length; i++)
            _slimeTextures[i] = LocalAssets.Image($"Misc/Sky_Slime_{i + 1}");
        for (int i = 0; i < _partyTextures.Length; i++)
            _partyTextures[i] = LocalAssets.Image($"Extra_{69 + i}");
        var stormNoise = LocalAssets.Image("StormNoise");
        var stormShader = GD.Load<Shader>("res://src/world/weather_noise_filter.gdshader");
        if (stormNoise != null && stormShader != null)
        {
            _stormNoiseTextureWidth = Mathf.Max(1, stormNoise.GetWidth());
            _stormNoiseTextureHeight = Mathf.Max(1, stormNoise.GetHeight());
            StormNoiseFilterImageSize = new Vector2(_stormNoiseTextureWidth, _stormNoiseTextureHeight);
            _stormNoiseMaterial = new ShaderMaterial { Shader = stormShader };
            _stormNoiseMaterial.SetShaderParameter("noise_tex", stormNoise);
            _stormNoiseRect = new ColorRect
            {
                Name = "StormNoiseFilter",
                Color = Colors.White,
                MouseFilter = MouseFilterEnum.Ignore,
                Material = _stormNoiseMaterial,
                Visible = false,
            };
            AddChild(_stormNoiseRect);
        }
        var gradient = new Gradient
        {
            Offsets = [0f, 0.18f, 0.52f, 1f],
            Colors = [
                new Color(0f, 0f, 0f, 0f),
                new Color(0f, 0f, 0f, 0.16f),
                new Color(0f, 0f, 0f, 0.74f),
                new Color(0f, 0f, 0f, 0.97f),
            ],
        };
        _blackoutVignette = new GradientTexture2D
        {
            Gradient = gradient,
            Width = 256,
            Height = 256,
            Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f),
            FillTo = new Vector2(1f, 0.5f),
        };
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private void SpawnSkySlime(Vector2 viewport, bool anywhere = false)
    {
        int variant = GD.Randf() < 1f / 60f ? 3 : GD.Randf() < 1f / 30f ? 2 : GD.RandRange(0, 1);
        float y = anywhere
            ? (float)GD.RandRange(-viewport.Y * 0.1, viewport.Y * 0.9)
            : (float)GD.RandRange(-viewport.Y * 0.35, -24f);
        _skySlimes.Add(new SkySlime
        {
            Variant = variant,
            Position = new Vector2((float)GD.RandRange(-24f, viewport.X + 24f), y),
            Speed = (float)GD.RandRange(100f, 165f),
            Scale = (float)GD.RandRange(1.9, 3.1),
            FrameTime = (float)GD.RandRange(0f, 0.4f),
        });
    }

    private void UpdateSkySlimes(float dt, Vector2 viewport, bool active, float windSign, float windAbs)
    {
        if (active)
        {
            while (_skySlimes.Count < SkySlimeTargetCount)
                SpawnSkySlime(viewport, anywhere: _skySlimes.Count == 0);
        }
        for (int i = _skySlimes.Count - 1; i >= 0; i--)
        {
            var slime = _skySlimes[i];
            slime.FrameTime += dt;
            slime.Position.Y += slime.Speed * dt;
            slime.Position.X += (windSign * 14f * windAbs +
                Mathf.Sin(_windPhase * 1.7f + slime.FrameTime * 2.1f) * 8f) * dt;
            Texture2D? texture = slime.Variant >= 0 && slime.Variant < _slimeTextures.Length
                ? _slimeTextures[slime.Variant] : null;
            float frameHeight = texture != null ? texture.GetHeight() / 4f : 24f;
            float height = frameHeight * slime.Scale;
            if (slime.Position.Y > viewport.Y + height + 20f)
            {
                if (active)
                {
                    slime.Position = new Vector2((float)GD.RandRange(-24f, viewport.X + 24f),
                        (float)GD.RandRange(-viewport.Y * 0.35, -24f));
                    slime.FrameTime = 0f;
                }
                else
                {
                    _skySlimes.RemoveAt(i);
                }
            }
        }
    }

    private void UpdatePartyBalloons(float dt, Vector2 viewport, bool active, float windSign, float windAbs)
    {
        if (active)
        {
            while (_partyBalloons.Count < PartyBalloonTargetCount)
            {
                int variant = GD.RandRange(0, 19) == 0 ? 2 : GD.RandRange(0, 1);
                _partyBalloons.Add(new PartyBalloon
                {
                    Variant = variant,
                    Position = new Vector2((float)GD.RandRange(-30f, viewport.X + 30f),
                        (float)GD.RandRange(viewport.Y * 0.1f, viewport.Y * 0.95f)),
                    Speed = (float)GD.RandRange(28f, 68f),
                    Scale = (float)GD.RandRange(1.8f, 2.9f),
                    FrameTime = (float)GD.RandRange(0f, 0.5f),
                });
            }
        }
        for (int i = _partyBalloons.Count - 1; i >= 0; i--)
        {
            var balloon = _partyBalloons[i];
            balloon.FrameTime += dt;
            balloon.Position.Y -= balloon.Speed * dt;
            balloon.Position.X += (windSign * 18f * windAbs +
                Mathf.Sin(_windPhase * 1.3f + balloon.FrameTime * 1.9f) * 10f) * dt;
            Texture2D? texture = balloon.Variant >= 0 && balloon.Variant < _partyTextures.Length
                ? _partyTextures[balloon.Variant] : null;
            float height = texture != null ? texture.GetHeight() / 3f * balloon.Scale : 60f;
            if (balloon.Position.Y < -height - 10f)
            {
                if (active)
                {
                    balloon.Position = new Vector2((float)GD.RandRange(-30f, viewport.X + 30f),
                        (float)GD.RandRange(viewport.Y * 0.6f, viewport.Y + 30f));
                    balloon.FrameTime = 0f;
                }
                else
                {
                    _partyBalloons.RemoveAt(i);
                }
            }
        }
    }

    public void Tick(float dt)
    {
        if (Manager == null) return;
        Vector2 viewport = Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return;
        bool stormEffects = GameSettings.StormEffects;
        bool blizzard = stormEffects && Manager.BlizzardActive;
        float outsideWeather = Mathf.Clamp(Manager.OutsideWeatherEffectIntensity, 0f, 1f);
        // Vanilla SceneState.Update blizzard visual intensity: min(1, cloudAlpha*2) *
        // outsideWeatherEffectIntensity.
        BlizzardOverlayStrength = blizzard
            ? Mathf.Clamp(Manager.CloudAlpha * 2f, 0f, 1f) * outsideWeather
            : 0f;
        // Vanilla Sandstorm.ShowSandstormVisuals requires Happening && ZoneSandstorm.
        bool sandstorm = stormEffects && !blizzard && Manager.SandstormHappening &&
            Manager.SandstormZoneVisible;
        SandstormOverlayStrength = sandstorm
            ? Mathf.Clamp(Manager.SandstormSeverity * 1.5f, 0f, 1f)
            : 0f;
        // Vanilla BlizzardSky/SandstormSky CustomSky.Update opacity fades 1 per second.
        float skyStep = Mathf.Max(0f, dt);
        BlizzardSkyOpacity = Mathf.MoveToward(BlizzardSkyOpacity, blizzard ? 1f : 0f, skyStep);
        SandstormSkyOpacity = Mathf.MoveToward(SandstormSkyOpacity, sandstorm ? 1f : 0f, skyStep);
        UpdateStormNoiseFilter(dt, blizzard, sandstorm);
        bool windy = stormEffects && !blizzard && Manager.IsWindyDay && !sandstorm;
        bool slimeRain = Manager.IsSlimeRain;
        bool eclipse = Manager.IsSolarEclipse || Manager.EclipseLight > 0.001f;
        bool party = Manager.IsPartyActive;
        EclipseOverlayAlpha = Mathf.Clamp(Manager.EclipsePostProcessDarkness, 0f, 1f);
        BloodMoonOverlayAlpha = Mathf.Clamp(Manager.BloodMoonPostProcessAlpha, 0f, 1f);
        BlackoutOverlayAlpha = Mathf.Clamp(Manager.BlackoutPostProcessAlpha, 0f, 1f);
        _mistPhase += dt * 0.55f;
        // Vanilla Sandstorm.EmitDust: if |windSpeedCurrent| < 0.01 no dust; target
        // ~= 1000*(screenWidth/1920) * (gfxQuality*0.5+0.5) + 100*(screenWidth/1920).
        float windCurrentAbs = Mathf.Abs(Manager.WindSpeedCurrent);
        int targetSand = 0;
        if (sandstorm && windCurrentAbs >= 0.01f)
        {
            float screenRatio = viewport.X / 1920f;
            targetSand = Mathf.Max(1, Mathf.RoundToInt(1100f * screenRatio));
        }
        SandstormDustTargetCount = targetSand;
        int targetWind = windy ? 72 : 0;
        int targetSnow = blizzard ? Mathf.RoundToInt(170f * BlizzardOverlayStrength) : 0;
        int currentSand = 0, currentWind = 0, currentSnow = 0;
        foreach (var p in _particles)
        {
            if (p.Kind == 0) currentSand++;
            else if (p.Kind == 1) currentWind++;
            else currentSnow++;
        }
        _windPhase += dt;
        float windSign = Math.Sign(Manager.WindSpeedCurrent);
        if (windSign == 0f) windSign = Math.Sign(Manager.WindSpeedTarget);
        if (windSign == 0f) windSign = 1f;
        float windAbs = Math.Max(0.15f, Math.Abs(Manager.WindSpeedCurrent));
        UpdateSkySlimes(dt, viewport, slimeRain, windSign, windAbs);
        UpdatePartyBalloons(dt, viewport, party, windSign, windAbs);
        if (currentSand < targetSand)
        {
            _spawnAccumulator += dt * 180f;
            int toSpawn = Math.Min(26, targetSand - currentSand);
            for (int i = 0; i < toSpawn; i++)
                SpawnSandParticle(viewport, windSign, windAbs);
        }
        if (currentWind < targetWind)
        {
            _spawnAccumulator += dt * 36f;
            int toSpawn = Math.Min(8, targetWind - currentWind);
            for (int i = 0; i < toSpawn; i++)
                SpawnWindParticle(viewport, windSign, windAbs);
        }
        if (currentSnow < targetSnow)
        {
            int toSpawn = Math.Min(26, targetSnow - currentSnow);
            for (int i = 0; i < toSpawn; i++)
                SpawnBlizzardParticle(viewport, windSign, windAbs);
        }
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            if (p.Kind == 0)
            {
                // Vanilla Dust.cs type 268: velocity *= 1.0050251, scale += 0.01 per tick
                // (and -0.05 while Sandstorm.ShowSandstormVisuals is false), Y = sin(X*0.004398)*2+3.
                float ticks = dt * 60f;
                p.Velocity *= Mathf.Pow(1.0050251f, ticks);
                p.Scale += sandstorm ? 0.01f * ticks : -0.05f * ticks;
                p.Velocity.Y = (Mathf.Sin(p.Position.X * 0.004398f) * 2f + 3f) * 60f;
            }
            p.Position += p.Velocity * dt;
            if (p.Kind == 1)
                p.Velocity.Y += Mathf.Sin(_windPhase * 2.6f + p.Position.X * 0.01f) * 12f * dt;
            else if (p.Kind == 2)
            {
                p.Position.X += Mathf.Sin(_windPhase * 3.1f + p.Sub * 1.7f + p.Position.Y * 0.01f) * 34f * dt;
                p.Velocity.Y += 30f * dt;
            }
            bool remove = p.Kind == 0
                ? (p.Scale <= 0f || p.Position.X < -120f || p.Position.X > viewport.X + 120f ||
                   p.Position.Y > viewport.Y + 120f)
                : p.Kind == 1
                    ? (p.Position.X < -60f || p.Position.X > viewport.X + 60f)
                    : (p.Position.Y > viewport.Y + 70f ||
                       p.Position.X < -90f || p.Position.X > viewport.X + 90f);
            if (remove) _particles.RemoveAt(i);
        }
        bool hasVisuals = blizzard || sandstorm || windy || slimeRain || eclipse || party ||
            BlizzardSkyOpacity > 0.001f || SandstormSkyOpacity > 0.001f ||
            StormNoiseFilterVisible ||
            BloodMoonOverlayAlpha > 0.001f || BlackoutOverlayAlpha > 0.001f ||
            _skySlimes.Count > 0 || _partyBalloons.Count > 0 ||
            Manager.LightningFlash > 0.001f || _particles.Count > 0;
        if (hasVisuals || _hadVisuals)
            QueueRedraw();
        _hadVisuals = hasVisuals;
    }

    private void UpdateStormNoiseFilter(float dt, bool blizzard, bool sandstorm)
    {
        if (_stormNoiseRect == null || _stormNoiseMaterial == null) return;
        Color skies = Manager?.MainScene?.DayCycleNode?.ColorOfTheSkies ?? Colors.White;
        float outside = Mathf.Clamp(Manager?.OutsideWeatherEffectIntensity ?? 1f, 0f, 1f);
        if (blizzard || BlizzardSkyOpacity > 0.001f)
        {
            // SceneState.Update blizzard filter/overlay (no Deerclops):
            // num11 = min(1, cloudAlpha*2) * outside;
            // filter opacity = num11 * effectOpacity, overlay opacity = 1 - num11;
            // intensity = outside * 0.4*min(1,cloudAlpha*2)*0.9 + 0.1.
            float strength = Mathf.Clamp(Manager?.CloudAlpha ?? 0f, 0f, 1f) * 2f;
            strength = Mathf.Clamp(strength, 0f, 1f);
            float filterAmount = strength * outside;
            float filterOpacity = BlizzardSkyOpacity * filterAmount;
            float overlayOpacity = BlizzardSkyOpacity * (1f - filterAmount);
            float intensity = outside * 0.4f * strength * 0.9f + 0.1f;
            // BlizzardShaderData.Update wind smoothing and panned noise target.
            float wind = Manager?.WindSpeedCurrent ?? 0f;
            if (wind >= 0f && wind <= 0.1f) wind = 0.1f;
            else if (wind <= 0f && wind >= -0.1f) wind = -0.1f;
            float frameWeight = 1f - Mathf.Pow(0.95f, Mathf.Max(0f, dt) * 60f);
            _blizzardNoiseWindSpeed = Mathf.Lerp(_blizzardNoiseWindSpeed, wind, frameWeight);
            Vector2 direction = ComputeBlizzardNoiseDirection(_blizzardNoiseWindSpeed);
            _blizzardNoisePosition += direction * dt;
            _blizzardNoisePosition = new Vector2(
                Mathf.PosMod(_blizzardNoisePosition.X, 10f),
                Mathf.PosMod(_blizzardNoisePosition.Y, 10f));
            ApplyStormNoiseFilter(
                new Color(1f, 1f, 1f), new Color(0.7f, 0.7f, 1f),
                new Vector2(3f, 0.75f), _blizzardNoisePosition, intensity, filterOpacity,
                overlayOpacity, skies, direction, blizzard: true);
        }
        else if (sandstorm || SandstormSkyOpacity > 0.001f)
        {
            // SceneState.Update sandstorm filter/overlay:
            // filter opacity = min(1, severity*1.5) * outside * effectOpacity;
            // overlay opacity = min(1, severity*1.5) * (1 - outside) * effectOpacity;
            // filter intensity = outside * 0.4 * min(1, severity).
            float severity = Mathf.Clamp(Manager?.SandstormSeverity ?? 0f, 0f, 1f);
            float strength = Mathf.Min(1f, severity * 1.5f);
            float filterOpacity = SandstormSkyOpacity * strength * outside;
            float overlayOpacity = SandstormSkyOpacity * strength * (1f - outside);
            float intensity = outside * 0.4f * Mathf.Min(1f, severity);
            // SandstormShaderData.Update panned noise target.
            Vector2 direction = ComputeSandstormNoiseDirection(Manager?.WindSpeedCurrent ?? 0f);
            _sandstormNoisePosition += direction * dt;
            _sandstormNoisePosition = new Vector2(
                Mathf.PosMod(_sandstormNoisePosition.X, 10f),
                Mathf.PosMod(_sandstormNoisePosition.Y, 10f));
            ApplyStormNoiseFilter(
                new Color(1.1f, 1f, 0.5f), new Color(0.7f, 0.5f, 0.3f),
                Vector2.One, _sandstormNoisePosition, intensity, filterOpacity,
                overlayOpacity, skies, direction, blizzard: false);
        }
        else
        {
            StormNoiseFilterOpacity = 0f;
            StormNoiseOverlayOpacity = 0f;
            StormNoiseFilterIntensity = 0f;
            if (_stormNoiseRect != null) _stormNoiseRect.Visible = false;
            Manager?.MainScene?.DayCycleNode?.SkyBackdrop?.SetStormBackgroundOverlay(
                0f, 0f, Colors.White, Colors.White,
                new Vector2(256f, 256f), new Vector2(1920f, 1200f),
                Vector2.Zero, Vector2.Zero, Vector2.Zero, false, Colors.White);
        }
    }

    /// <summary>Vanilla SandstormShaderData.Update direction vector.</summary>
    public static Vector2 ComputeSandstormNoiseDirection(float windSpeedCurrent)
    {
        Vector2 vector = new Vector2(-windSpeedCurrent, -1f) * new Vector2(20f, 0.1f);
        if (vector.LengthSquared() > 0.000001f) vector = vector.Normalized();
        return vector * new Vector2(2f, 0.2f);
    }

    /// <summary>Vanilla BlizzardShaderData.Update direction vector from smoothed windSpeed.</summary>
    public static Vector2 ComputeBlizzardNoiseDirection(float smoothedWindSpeed)
    {
        Vector2 vector = new Vector2(-smoothedWindSpeed, -1f) * new Vector2(10f, 2f);
        if (vector.LengthSquared() > 0.000001f) vector = vector.Normalized();
        return vector * new Vector2(0.8f, 0.6f);
    }

    /// <summary>
    /// Map the active 3D camera into the side-view screenPosition pixel space vanilla
    /// ScreenShaderData derives from Main.screenPosition (16 px per tile, Y downward).
    /// </summary>
    private Vector2 ResolveStormNoiseRawScreenPosition(Vector2 viewport)
    {
        var main = Manager?.MainScene;
        var cam = IsInsideTree() ? GetViewport()?.GetCamera3D() : null;
        if (main != null && main.Terrain != null && cam != null && GodotObject.IsInstanceValid(cam))
        {
            Vector3 local = main.Terrain.ToLocal(cam.GlobalPosition);
            return new Vector2(
                local.X * 16f - viewport.X * 0.5f,
                -local.Y * 16f - viewport.Y * 0.5f);
        }
        return new Vector2(-viewport.X * 0.5f, -viewport.Y * 0.5f);
    }

    private void ApplyStormNoiseFilter(
        Color primary, Color secondary, Vector2 imageScale, Vector2 position,
        float intensity, float opacity, float overlayOpacity, Color skies,
        Vector2 direction, bool blizzard)
    {
        StormNoiseFilterOpacity = Mathf.Clamp(opacity, 0f, 1f);
        StormNoiseOverlayOpacity = Mathf.Clamp(overlayOpacity, 0f, 1f);
        StormNoiseFilterIntensity = intensity;
        StormNoiseFilterPosition = position;
        StormNoiseFilterDirection = direction;
        StormNoiseFilterImageSize = new Vector2(
            Mathf.Max(1f, _stormNoiseTextureWidth * imageScale.X),
            Mathf.Max(1f, _stormNoiseTextureHeight * imageScale.Y));
        Vector2 offscreen = new(VanillaOffScreenRange, VanillaOffScreenRange);
        StormNoiseFilterTargetPosition = position - offscreen;
        Vector2 viewport = Size;
        if (viewport.X < 1f || viewport.Y < 1f) viewport = new Vector2(1920f, 1200f);
        StormNoiseFilterScreenPosition = ResolveStormNoiseRawScreenPosition(viewport) - offscreen;
        StormNoiseFilterSwirlFrequency = blizzard ? BlizzardSwirlFrequency : SandstormSwirlFrequency;
        StormNoiseFilterDirectionScale = blizzard ? BlizzardDirectionScale : SandstormDirectionScale;
        StormNoiseFilterColorBoost = blizzard ? BlizzardForegroundColorBoost : SandstormForegroundColorBoost;
        StormNoiseFilterFeather = blizzard ? BlizzardForegroundFeather : SandstormForegroundFeather;
        StormNoiseFilterVignetteOffset = blizzard ? BlizzardVignetteRadiusOffset : SandstormVignetteRadiusOffset;
        // SimpleOverlay Landscape branch: actually rendered on the sky backdrop behind terrain.
        Manager?.MainScene?.DayCycleNode?.SkyBackdrop?.SetStormBackgroundOverlay(
            StormNoiseOverlayOpacity, intensity, primary, secondary,
            StormNoiseFilterImageSize, viewport, StormNoiseFilterScreenPosition,
            StormNoiseFilterTargetPosition, direction, blizzard, skies);
        if (_stormNoiseRect == null || _stormNoiseMaterial == null) return;
        _stormNoiseRect.Position = Vector2.Zero;
        _stormNoiseRect.Size = viewport;
        _stormNoiseRect.Visible = StormNoiseFilterOpacity > 0.001f;
        _stormNoiseMaterial.SetShaderParameter("primary_color",
            new Vector3(primary.R, primary.G, primary.B));
        _stormNoiseMaterial.SetShaderParameter("secondary_color",
            new Vector3(secondary.R, secondary.G, secondary.B));
        _stormNoiseMaterial.SetShaderParameter("image_size", StormNoiseFilterImageSize);
        _stormNoiseMaterial.SetShaderParameter("screen_resolution", viewport);
        _stormNoiseMaterial.SetShaderParameter("screen_position", StormNoiseFilterScreenPosition);
        _stormNoiseMaterial.SetShaderParameter("target_position", StormNoiseFilterTargetPosition);
        _stormNoiseMaterial.SetShaderParameter("direction_x", direction.X);
        _stormNoiseMaterial.SetShaderParameter("intensity", intensity);
        _stormNoiseMaterial.SetShaderParameter("opacity", StormNoiseFilterOpacity);
        _stormNoiseMaterial.SetShaderParameter("sky_tint", new Vector3(skies.R, skies.G, skies.B));
        _stormNoiseMaterial.SetShaderParameter("swirl_frequency", StormNoiseFilterSwirlFrequency);
        _stormNoiseMaterial.SetShaderParameter("direction_scale", StormNoiseFilterDirectionScale);
        _stormNoiseMaterial.SetShaderParameter("color_boost", StormNoiseFilterColorBoost);
        _stormNoiseMaterial.SetShaderParameter("feather", StormNoiseFilterFeather);
        _stormNoiseMaterial.SetShaderParameter("vignette_radius_offset", StormNoiseFilterVignetteOffset);
    }

    /// <summary>
    /// Vanilla Sandstorm.EmitDust WeightedRandom palette: weights are the nearby tile
    /// counts of normal / corrupt / crimson / hallow sand groups. If all are zero the
    /// first (normal sand) entry is returned, matching WeightedRandom's default path.
    /// </summary>
    public int PickSandstormPaletteIndex(int roll = -1)
    {
        int w0 = Manager?.PlayerSandstormYellowTileCount ?? 0;
        int w1 = Manager?.PlayerSandstormPurpleTileCount ?? 0;
        int w2 = Manager?.PlayerSandstormCrimsonTileCount ?? 0;
        int w3 = Manager?.PlayerSandstormHallowTileCount ?? 0;
        int total = w0 + w1 + w2 + w3;
        if (total <= 0) return 0;
        int pick = roll < 0 ? GD.RandRange(0, total - 1) : Math.Clamp(roll, 0, total - 1);
        if (pick < w0) return 0;
        if (pick < w0 + w1) return 1;
        if (pick < w0 + w1 + w2) return 2;
        return 3;
    }

    private void SpawnSandParticle(Vector2 viewport, float windSign, float windAbs)
    {
        // Vanilla Sandstorm.EmitDust Dust 268 spawn geometry, velocity and weighted palette.
        float severity = Mathf.Clamp(Manager?.SandstormSeverity ?? 0f, 0f, 1f);
        float num3 = windSign * Mathf.Lerp(0.9f, 1f, Mathf.Clamp(windAbs, 0f, 1f));
        float desertCount = Mathf.Max(100, Manager?.PlayerDesertSandTileCount ?? 0);
        float num4 = 2000f / desertCount;
        float value = Mathf.Clamp(3f / num4, 0.77f, 1f);
        float num12 = Mathf.Lerp(0.2f, 0.35f, severity);
        float num13 = Mathf.Lerp(0.5f, 0.7f, severity);
        float speedX = (num3 * 5f + (float)GD.RandRange(0.0, 1.0) + num3 * num13 * 20f) *
            (1f + num12 * 0.5f) * (1f + num12) * value * 60f;
        float screenWidth = viewport.X;
        float x = (float)GD.RandRange(0.0, screenWidth + 1000f) - 500f;
        float y = (float)GD.RandRange(-50.0, 0.0);
        if (GD.RandRange(0, 2) == 0 && windSign > 0f)
            x = (float)GD.RandRange(-500.0, 0.0);
        else if (GD.RandRange(0, 2) == 0 && windSign < 0f)
            x = screenWidth + (float)GD.RandRange(0.0, 500.0);
        if (x < 0f || x > screenWidth)
            y += (float)GD.RandRange(0.0, viewport.Y * 0.9f);
        // Vanilla WeightedRandom<Color> palette weighted by nearby SceneMetrics tile counts
        // for normal / corrupt / crimson / hallow sand variants.
        int paletteIndex = PickSandstormPaletteIndex();
        Color baseColor = SandstormPalette[paletteIndex];
        float initialY = (2f + (float)GD.RandRange(0.0, 0.2f)) * 0.35f * 60f;
        _particles.Add(new WeatherParticle
        {
            DustId = 268,
            Sub = GD.RandRange(0, 2),
            Kind = 0,
            Position = new Vector2(x, y),
            Velocity = new Vector2(speedX, initialY),
            Scale = 0.9f,
            Alpha = 1f,
            Tint = new Color(baseColor.R, baseColor.G, baseColor.B, baseColor.A),
        });
    }

    private void SpawnWindParticle(Vector2 viewport, float windSign, float windAbs)
    {
        float x = windSign > 0f
            ? (float)GD.RandRange(-50f, viewport.X)
            : (float)GD.RandRange(0f, viewport.X + 50f);
        float y = (float)GD.RandRange(viewport.Y * 0.12f, viewport.Y * 0.96f);
        float speedX = windSign * (140f + 340f * windAbs) * (float)GD.RandRange(0.85, 1.2);
        var color = new Color(0.82f, 0.94f, 0.68f, (float)GD.RandRange(0.45f, 0.82f));
        _particles.Add(new WeatherParticle
        {
            DustId = 76,
            Sub = GD.RandRange(0, 2),
            Kind = 1,
            Position = new Vector2(x, y),
            Velocity = new Vector2(speedX, (float)GD.RandRange(-18f, 34f)),
            Scale = (float)GD.RandRange(1.35, 2.45),
            Alpha = (float)GD.RandRange(0.55, 0.9),
            Tint = color,
        });
    }

    private void SpawnBlizzardParticle(Vector2 viewport, float windSign, float windAbs)
    {
        float x = (float)GD.RandRange(-70f, viewport.X + 70f);
        float y = (float)GD.RandRange(-60f, viewport.Y * 0.2f);
        if (GD.Randf() < 0.45f)
            y = (float)GD.RandRange(0f, viewport.Y);
        float speedX = windSign * (120f + 320f * windAbs) * (float)GD.RandRange(0.75, 1.2);
        float speedY = (float)GD.RandRange(150.0, 330.0);
        _particles.Add(new WeatherParticle
        {
            DustId = 76,
            Sub = GD.RandRange(0, 2),
            Kind = 2,
            Position = new Vector2(x, y),
            Velocity = new Vector2(speedX, speedY),
            Scale = (float)GD.RandRange(1.2, 2.6),
            Alpha = (float)GD.RandRange(0.55, 0.95),
            Tint = new Color(0.92f, 0.96f, 1f, (float)GD.RandRange(0.65, 0.95)),
        });
    }

    public override void _Draw()
    {
        if (Manager == null) return;
        Vector2 viewport = Size;
        if (viewport.X <= 0f || viewport.Y <= 0f) return;

        float eclipseLight = EclipseOverlayAlpha > 0.001f
            ? EclipseOverlayAlpha
            : Mathf.Clamp(Manager.EclipseLight, 0f, 1f);
        if (eclipseLight > 0.001f)
        {
            // Main eclipse sky colors: R * (1 - 0.925*light), G * (1 - 0.96*light), B * (1 - light).
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(0.02f, 0.025f, 0.05f, 0.40f * eclipseLight));
            Color edge = new(0.01f, 0.015f, 0.03f, 0.18f * eclipseLight);
            DrawRect(new Rect2(0f, 0f, viewport.X * 0.10f, viewport.Y), edge);
            DrawRect(new Rect2(viewport.X * 0.90f, 0f, viewport.X * 0.10f, viewport.Y), edge);
            DrawRect(new Rect2(0f, 0f, viewport.X, viewport.Y * 0.08f), edge);
        }
        if (BloodMoonOverlayAlpha > 0.001f)
        {
            float blood = BloodMoonOverlayAlpha;
            // Blood Moon red fog filter + drifting crimson mist bands and vignette edges.
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(0.45f, 0.02f, 0.05f, 0.09f * blood));
            Color edge = new(0.20f, 0.01f, 0.025f, 0.22f * blood);
            DrawRect(new Rect2(0f, 0f, viewport.X * 0.14f, viewport.Y), edge);
            DrawRect(new Rect2(viewport.X * 0.86f, 0f, viewport.X * 0.14f, viewport.Y), edge);
            DrawRect(new Rect2(0f, 0f, viewport.X, viewport.Y * 0.10f), edge);
            DrawRect(new Rect2(0f, viewport.Y * 0.90f, viewport.X, viewport.Y * 0.10f), edge);
            for (int i = 0; i < 5; i++)
            {
                float y = viewport.Y * (0.48f + 0.105f * i) + Mathf.Sin(_mistPhase + i * 1.3f) * 16f;
                DrawRect(new Rect2(-40f, y, viewport.X + 80f, viewport.Y * 0.09f),
                    new Color(0.62f, 0.03f, 0.07f, 0.035f * blood));
            }
        }
        float severity = Mathf.Clamp(Manager.SandstormSeverity, 0f, 1f);
        Color skies = Manager.MainScene?.DayCycleNode?.ColorOfTheSkies ?? Colors.White;
        // Vanilla BlizzardSky.Draw: ColorOfTheSkies * opacity * 0.7 * min(1, cloudAlpha*2).
        float blizzardSkyStrength = Mathf.Clamp(Manager.CloudAlpha * 2f, 0f, 1f);
        if (BlizzardSkyOpacity > 0.001f && blizzardSkyStrength > 0.001f)
        {
            float t = BlizzardSkyOpacity * 0.7f * blizzardSkyStrength;
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(skies.R, skies.G, skies.B, 1f) * t);
        }
        // Vanilla SandstormSky.Draw: (0.85,0.66,0.33)*0.8*ColorOfTheSkies * opacity * min(1, severity*1.5).
        float sandstormSkyStrength = Mathf.Min(1f, severity * 1.5f);
        if (GameSettings.StormEffects && Manager.SandstormZoneVisible &&
            SandstormSkyOpacity > 0.001f && sandstormSkyStrength > 0.001f)
        {
            float t = SandstormSkyOpacity * sandstormSkyStrength;
            var sandColor = new Color(
                0.85f * 0.8f * skies.R,
                0.66f * 0.8f * skies.G,
                0.33f * 0.8f * skies.B,
                0.8f);
            DrawRect(new Rect2(Vector2.Zero, viewport), sandColor * t);
        }
        if (_dust != null && GameSettings.StormEffects)
        {
            foreach (var p in _particles)
            {
                int column = p.DustId % 100;
                int band = p.DustId / 100;
                var source = new Rect2(column * 10f, (band * 3 + p.Sub) * 10f, 8f, 8f);
                float size = 8f * p.Scale;
                var destination = new Rect2(p.Position - Vector2.One * size * 0.5f,
                    Vector2.One * size);
                var tint = p.Tint;
                tint.A = p.Tint.A * p.Alpha;
                DrawTextureRectRegion(_dust, destination, source, tint);
            }
        }
        if (Manager.IsPartyActive || _partyBalloons.Count > 0)
        {
            foreach (var balloon in _partyBalloons)
            {
                if (balloon.Variant < 0 || balloon.Variant >= _partyTextures.Length) continue;
                var texture = _partyTextures[balloon.Variant];
                if (texture == null) continue;
                float frameWidth = texture.GetWidth() / 3f;
                float frameHeight = texture.GetHeight() / 3f;
                int frame = ((int)(balloon.FrameTime * 4.3f)) % 3;
                var source = new Rect2(frame * frameWidth, 0f, frameWidth, frameHeight);
                var destination = new Rect2(balloon.Position,
                    new Vector2(frameWidth, frameHeight) * balloon.Scale);
                DrawTextureRectRegion(texture, destination, source, new Color(1f, 1f, 1f, 0.95f));
            }
        }
        if (Manager.IsSlimeRain || _skySlimes.Count > 0)
        {
            DrawRect(new Rect2(Vector2.Zero, viewport), new Color(0.35f, 0.72f, 0.35f, 0.07f));
            foreach (var slime in _skySlimes)
            {
                if (slime.Variant < 0 || slime.Variant >= _slimeTextures.Length) continue;
                var texture = _slimeTextures[slime.Variant];
                if (texture == null) continue;
                float frameWidth = texture.GetWidth();
                float frameHeight = texture.GetHeight() / 4f;
                int frame = ((int)(slime.FrameTime * 10f)) % 4;
                var source = new Rect2(0f, frame * frameHeight, frameWidth, frameHeight);
                var destination = new Rect2(slime.Position,
                    new Vector2(frameWidth, frameHeight) * slime.Scale);
                DrawTextureRectRegion(texture, destination, source, new Color(1f, 1f, 1f, 0.92f));
            }
        }
        float flash = Mathf.Clamp(Manager.LightningFlash, 0f, 1f);
        if (!GameSettings.FlashyEffectsWorld) flash *= 0.22f;
        if (flash > 0.001f)
        {
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(0.9f, 0.94f, 1f, flash * 0.55f));
            if (GameSettings.FlashyEffectsWorld && Manager.LightningBoltVisible && flash > 0.2f)
            {
                var points = new Vector2[9];
                float baseX = viewport.X * (0.25f + ((_boltSeed * 37) % 50) / 100f);
                for (int i = 0; i < points.Length; i++)
                {
                    float t = i / (float)(points.Length - 1);
                    float jitter = i == 0 || i == points.Length - 1
                        ? 0f
                        : (((_boltSeed * (i + 3) * 17) % 90) - 45f);
                    points[i] = new Vector2(
                        baseX + jitter + (float)Math.Sin(i * 1.7f) * 18f,
                        viewport.Y * 0.06f + t * viewport.Y * 0.62f);
                }
                DrawPolyline(points, new Color(0.95f, 0.97f, 1f, flash * 0.95f), 4f, true);
                DrawPolyline(points, new Color(0.55f, 0.75f, 1f, flash * 0.5f), 10f, true);
                _boltSeed = (_boltSeed * 13 + 7) % 997;
            }
        }
        if (BlackoutOverlayAlpha > 0.001f && _blackoutVignette != null)
        {
            // Torch God Blackout: darken the view into a soft vignette around the player
            // while keeping nearby torch light readable (vanilla player.blackout).
            DrawTextureRect(_blackoutVignette, new Rect2(Vector2.Zero, viewport), false,
                new Color(1f, 1f, 1f, BlackoutOverlayAlpha));
        }
    }
}
