using System;
using Godot;
using Terraria3D.world;

namespace Terraria3D.audio;

/// <summary>Inputs used by Main.UpdateAudio's case 28 (Rain Ambience) / case 45 (Wind Ambience).</summary>
public sealed class AmbientLayerContext
{
    public bool InRain { get; set; }
    public float CloudAlpha { get; set; }
    public float WindSpeedCurrent { get; set; }
    public float Atmo { get; set; } = 1f;
    public float ShimmerAlpha { get; set; }
    public bool SurfaceAtmospherics { get; set; } = true;
    public bool InSnowZone { get; set; }
    public bool Sandstorm { get; set; }
    public float AmbientVolume { get; set; } = 1f;
}

/// <summary>
/// Independent vanilla ambient loops Music_28 (Rain Ambience) and Music_45
/// (Wind Ambience). Mirrors Main.UpdateAudio cases 28/45 and
/// LegacyAudioSystem.UpdateAmbientCueState / UpdateAmbientCueTowardStopping:
/// - rain weight = clamp(cloudAlpha/9*10*0.5 + 0.5, <=1) * (1-shimmerAlpha) * atmo^4,
///   active while ZoneRain &amp;&amp; !ZoneSnow (ZoneRain is cancelled by sandstorms);
/// - wind weight = clamp(|windSpeedCurrent|*0.7 + 0.3, <=1) * 0.9 *
///   (1-shimmerAlpha) * atmo^4, active while |wind| >= 0.4 &amp;&amp; SurfaceAtmospherics;
/// - fades advance 0.005 per 60 Hz tick, with a newly started layer waiting one
///   tick before its fade begins; stopping layers stop immediately at fade 0.
/// AudioStreamPlayers live on the "Ambient" routing bus (unity gain) and apply
/// GameSettings.AmbientVolume (Main.ambientVolume) per voice, matching vanilla
/// SceneState.UpdateAudio's ambientVolume argument.
/// - atmo uses Main.UpdateAtmosphereTransparencyToSkyColor with the global TerrainPass
///   worldSurface row: tileY = SkyCeilingY - localY, surfaceRow = max(1,
///   WorldEvents.GlobalWorldSurfaceRow) shared with rain and background lightning,
///   num = (vanillaMaxTilesX(worldSize)/4200)^2.
/// </summary>
public partial class VanillaAmbientAudio : Node
{
    public const float FadeStepPerTick = 0.005f;
    public const float WindActivationThreshold = 20f / 50f;
    private const float EnvironmentRefreshSeconds = 1f;

    private AudioStreamPlayer? _rainVoice;
    private AudioStreamPlayer? _windVoice;
    private bool _audioEnabled;
    private float _environmentRefreshTimer;
    private bool _inSnowZone;
    private bool _inShimmerZone;
    private float _atmo = 1f;

    private float _rainFade;
    private float _windFade;
    private bool _rainPrimed;
    private bool _windPrimed;
    private float _rainWeight;
    private float _windWeight;
    private float _rainLinear;
    private float _windLinear;
    private float _rainOutput;
    private float _windOutput;
    private bool _rainActive;
    private bool _windActive;

    public AmbientLayerContext LastContext { get; private set; } = new();
    public float LastAtmoForTest => LastContext.Atmo;
    public bool VoicesConfigured => _rainVoice != null && _windVoice != null;
    public string BusName => ResolveBusName();
    public bool RainAmbienceActive => _rainActive;
    public bool WindAmbienceActive => _windActive;
    public float RainTargetWeight => _rainWeight;
    public float WindTargetWeight => _windWeight;
    public float RainFade => _rainFade;
    public float WindFade => _windFade;
    public float RainLinearVolume => _rainLinear;
    public float WindLinearVolume => _windLinear;
    public float RainOutputVolume => _rainOutput;
    public float WindOutputVolume => _windOutput;
    public float RainBusFade => _rainLinear;
    public float WindBusFade => _windLinear;

    public override void _Ready()
    {
        _audioEnabled = DisplayServer.GetName() != "headless";
        GameSettings.EnsureMusicBus();
        EnsureVoices();
    }

    public override void _Process(double delta) => UpdateLayers((float)delta);

    public override void _ExitTree()
    {
        StopAllVoices();
        base._ExitTree();
    }

    private static string ResolveBusName() =>
        AudioServer.GetBusIndex("Ambient") >= 0 ? "Ambient" : "Master";

    private void EnsureVoices()
    {
        GameSettings.EnsureMusicBus();
        if (_rainVoice == null || !GodotObject.IsInstanceValid(_rainVoice))
            _rainVoice = CreateVoice("AmbientRainVoice", "res://resources/music/Music_28.ogg");
        if (_windVoice == null || !GodotObject.IsInstanceValid(_windVoice))
            _windVoice = CreateVoice("AmbientWindVoice", "res://resources/music/Music_45.ogg");
    }

    private AudioStreamPlayer? CreateVoice(string name, string path)
    {
        if (!ResourceLoader.Exists(path)) return null;
        var stream = GD.Load<AudioStreamOggVorbis>(path);
        if (stream == null) return null;
        stream.Loop = true;
        var player = new AudioStreamPlayer
        {
            Name = name,
            Bus = ResolveBusName(),
            Stream = stream,
            VolumeLinear = 0f,
        };
        AddChild(player);
        return player;
    }

    public void SyncBus()
    {
        string bus = ResolveBusName();
        if (_rainVoice != null && GodotObject.IsInstanceValid(_rainVoice) && _rainVoice.Bus != bus)
            _rainVoice.Bus = bus;
        if (_windVoice != null && GodotObject.IsInstanceValid(_windVoice) && _windVoice.Bus != bus)
            _windVoice.Bus = bus;
    }

    public void StopAllVoices()
    {
        StopVoice(_rainVoice);
        StopVoice(_windVoice);
    }

    private static void StopVoice(AudioStreamPlayer? voice)
    {
        if (voice == null || !GodotObject.IsInstanceValid(voice)) return;
        voice.Stop();
        voice.VolumeLinear = 0f;
    }

    public void TickForTest(float delta)
    {
        EnsureVoices();
        UpdateLayers(delta);
    }

    public void ResetStateForTest()
    {
        EnsureVoices();
        _rainFade = 0f;
        _windFade = 0f;
        _rainPrimed = false;
        _windPrimed = false;
        _rainWeight = 0f;
        _windWeight = 0f;
        _rainLinear = 0f;
        _windLinear = 0f;
        _rainOutput = 0f;
        _windOutput = 0f;
        _rainActive = false;
        _windActive = false;
        _environmentRefreshTimer = 0f;
        StopAllVoices();
    }

    public void SetAmbientVolumeForTest(float volume)
    {
        GameSettings.AmbientVolume = Mathf.Clamp(volume, 0f, 1f);
        GameSettings.EnsureMusicBus();
    }

    public float AmbientVolume => Mathf.Clamp(GameSettings.AmbientVolume, 0f, 1f);

    // ── Pure vanilla weight / gating formulas ────────────────────────

    /// <summary>Vanilla Main.UpdateAtmosphereTransparencyToSkyColor scale factor num^2.</summary>
    public static float VanillaAtmoNum(string worldSize)
    {
        float vanillaMaxTilesX = worldSize switch
        {
            "Small" => 4200f,
            "Large" => 8400f,
            _ => 6400f,
        };
        float num = vanillaMaxTilesX / 4200f;
        return num * num;
    }

    /// <summary>
    /// Vanilla atmo = clamp((tileY - (65 + 10*num)) / (worldSurface/5), 0, 1)
    /// using the global TerrainPass worldSurface row.
    /// </summary>
    public static float ComputeAtmoFromRow(float tileY, float surfaceRow, string worldSize)
    {
        float denom = Mathf.Max(1f, surfaceRow) / 5f;
        return Mathf.Clamp(
            (tileY - (65f + 10f * VanillaAtmoNum(worldSize))) / denom, 0f, 1f);
    }

    public float ComputeAtmoForTest(float tileY, float surfaceRow, string worldSize) =>
        ComputeAtmoFromRow(tileY, surfaceRow, worldSize);

    /// <summary>Main.UpdateAudio case 28 base volume (ambientVolume applied separately).</summary>
    public static float ComputeRainWeight(AmbientLayerContext c)
    {
        const float num10 = 0.5f;
        float num11 = c.CloudAlpha / 9f * 10f * num10 + (1f - num10);
        if (c.ShimmerAlpha > 0f) num11 *= 1f - c.ShimmerAlpha;
        if (num11 > 1f) num11 = 1f;
        num11 *= MathF.Pow(c.Atmo, 4f);
        return Mathf.Clamp(num11, 0f, 1f);
    }

    /// <summary>Main.UpdateAudio case 45 base volume (ambientVolume applied separately).</summary>
    public static float ComputeWindWeight(AmbientLayerContext c)
    {
        const float num6 = 0.7f;
        float num7 = Math.Abs(c.WindSpeedCurrent) * num6 + (1f - num6);
        if (c.ShimmerAlpha > 0f) num7 *= 1f - c.ShimmerAlpha;
        if (num7 > 1f) num7 = 1f;
        num7 *= 0.9f;
        num7 *= MathF.Pow(c.Atmo, 4f);
        return Mathf.Clamp(num7, 0f, 1f);
    }

    /// <summary>SceneMetrics.ZoneRain &amp;&amp; !ZoneSnow (case 28 UpdateAmbientCueState branch).</summary>
    public static bool ShouldPlayRainAmbience(AmbientLayerContext c) =>
        c.InRain && c.SurfaceAtmospherics && !c.InSnowZone && !c.Sandstorm;

    /// <summary>|windSpeedCurrent| >= 20/50 &amp;&amp; SurfaceAtmospherics (case 45 num9).</summary>
    public static bool ShouldPlayWindAmbience(AmbientLayerContext c) =>
        c.SurfaceAtmospherics && Math.Abs(c.WindSpeedCurrent) >= WindActivationThreshold;

    // ── Runtime evaluation ───────────────────────────────────────────

    private void UpdateLayers(float delta)
    {
        EnsureVoices();
        SyncBus();
        var main = ResolveMain();
        var cycle = main?.DayCycleNode;
        var events = main?.WorldEvents;
        bool forceEnvironment = _environmentRefreshTimer <= 0f;
        if (forceEnvironment)
        {
            _environmentRefreshTimer = EnvironmentRefreshSeconds;
            RefreshEnvironment(main);
        }
        else if (delta > 0f)
        {
            _environmentRefreshTimer -= delta;
        }

        bool inRain = events != null ? events.IsRaining : cycle?.RainActive == true;
        float cloudAlpha = events != null ? events.CloudAlpha : inRain ? 1f : 0f;
        bool sandstorm = events != null && events.SandstormHappening && events.SandstormSeverity > 0.01f;
        bool inSnow = _inSnowZone || events?.BlizzardActive == true;
        // Vanilla Main.UpdateAudio cases 28/45 use Main.shimmerAlpha (continuous 0..1
        // transition), not a binary biome flag. Fall back to biome detection only when
        // WorldEvents is unavailable.
        float shimmerAlpha = events != null
            ? Mathf.Clamp(events.ShimmerAlpha, 0f, 1f)
            : (_inShimmerZone ? 1f : 0f);
        var context = new AmbientLayerContext
        {
            InRain = inRain,
            CloudAlpha = Mathf.Clamp(cloudAlpha, 0f, 1f),
            WindSpeedCurrent = events?.WindSpeedCurrent ?? 0f,
            Atmo = Mathf.Clamp(_atmo, 0f, 1f),
            ShimmerAlpha = shimmerAlpha,
            SurfaceAtmospherics = (cycle?.CurrentDepth ?? DepthLayer.Surface) == DepthLayer.Surface,
            InSnowZone = inSnow,
            Sandstorm = sandstorm,
            AmbientVolume = AmbientVolume,
        };
        LastContext = context;

        _rainWeight = ComputeRainWeight(context);
        _windWeight = ComputeWindWeight(context);
        _rainActive = ShouldPlayRainAmbience(context);
        _windActive = ShouldPlayWindAmbience(context);
        float ambientVolume = context.AmbientVolume;

        UpdateVoice(
            _rainVoice,
            ref _rainFade,
            ref _rainPrimed,
            _rainActive,
            _rainWeight,
            delta,
            ambientVolume,
            out _rainLinear,
            out _rainOutput);
        UpdateVoice(
            _windVoice,
            ref _windFade,
            ref _windPrimed,
            _windActive,
            _windWeight,
            delta,
            ambientVolume,
            out _windLinear,
            out _windOutput);
    }

    private Main? ResolveMain()
    {
        if (GetTree()?.CurrentScene is Main current) return current;
        Node? node = GetParent();
        while (node != null)
        {
            if (node is Main main) return main;
            node = node.GetParent();
        }
        return null;
    }

    private void RefreshEnvironment(Main? main)
    {
        if (main?.Player == null || main.Terrain == null)
        {
            _inSnowZone = false;
            _inShimmerZone = false;
            _atmo = 1f;
            return;
        }
        try
        {
            string[] biomes = main.Player.GetActiveBiomeIds();
            _inSnowZone = Array.IndexOf(biomes, "Snow") >= 0;
            _inShimmerZone = Array.IndexOf(biomes, "Aether") >= 0 ||
                Array.IndexOf(biomes, "Shimmer") >= 0;
            Vector3 local = main.Terrain.ToLocal(main.Player.GlobalPosition);
            int vx = Mathf.FloorToInt(local.X);
            int vz = Mathf.FloorToInt(local.Z);
            int surface = BiomeDetector.GetPlayableSurfaceHeight(vx, vz);
            var events = main.WorldEvents;
            float surfaceRow = events is not null
                ? Mathf.Max(1f, events.GlobalWorldSurfaceRow)
                : Mathf.Max(1f, WorldPlan.SkyCeilingY - surface);
            float tileY = WeatherPlaneMapping.WorldRowAtLocalY(local.Y);
            _atmo = ComputeAtmoFromRow(tileY, surfaceRow, WorldPlan.WorldSize);
        }
        catch
        {
            _inSnowZone = false;
            _inShimmerZone = false;
            _atmo = 1f;
        }
    }

    private void UpdateVoice(
        AudioStreamPlayer? voice,
        ref float fade,
        ref bool primed,
        bool active,
        float weight,
        float delta,
        float ambientVolume,
        out float linear,
        out float output)
    {
        if (voice == null || !GodotObject.IsInstanceValid(voice) || voice.Stream == null)
        {
            linear = 0f;
            output = 0f;
            return;
        }
        float ticks = Mathf.Max(0f, delta) * 60f;
        if (active && weight > 0f)
        {
            if (ambientVolume <= 0f)
            {
                // LegacyAudioSystem.UpdateAmbientCueState: systemVolume==0 stops
                // immediately without advancing trackVolume; next non-zero tick
                // takes the not-playing branch and restarts without a fade step.
                if (voice.Playing) voice.Stop();
                primed = false;
            }
            else if (!primed)
            {
                // First active tick starts playback at the current fade without
                // incrementing it (LegacyAudioSystem returns after Play()).
                primed = true;
                if (_audioEnabled && !voice.Playing) voice.Play();
            }
            else
            {
                fade = Mathf.Min(1f, fade + FadeStepPerTick * ticks);
                if (_audioEnabled && !voice.Playing) voice.Play();
            }
        }
        else
        {
            // UpdateAmbientCueTowardStopping: fade 0.005/tick then Stop immediately.
            primed = false;
            if (fade > 0f)
                fade = Mathf.Max(0f, fade - FadeStepPerTick * ticks);
            if (fade <= 0f && voice.Playing)
                voice.Stop();
        }

        linear = fade * weight * ambientVolume;
        output = linear;
        voice.VolumeLinear = linear;
    }
}
