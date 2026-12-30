using System;
using System.Collections.Generic;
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
    private const float SandstormDurationMinimumTicks = 28800f;
    private const float SandstormDurationMaximumTicks = 86400f;
    private const float SandstormSeverityStepPerTick = 0.003f;
    private const float ThunderMinWindThreshold = 0.4f;

    public float WindSpeedCurrent { get; private set; }
    public float WindSpeedTarget { get; private set; }

    public bool SandstormHappening { get; private set; }
    public int SandstormTimeLeft => (int)Mathf.Ceil(_sandstormTimeLeftTicks);
    public float SandstormSeverity { get; private set; }
    public float SandstormIntendedSeverity { get; private set; }

    public float LightningFlash { get; private set; }
    public bool LightningBoltVisible { get; private set; }
    public int ThunderSoundCueCount { get; private set; }
    public int WeatherParticleCount => _weatherOverlay?.ActiveParticleCount ?? 0;
    public bool WeatherOverlayVisible => _weatherOverlay != null && _weatherOverlay.IsVisibleInTree();
    public bool BlizzardActive { get; private set; }
    public bool IsThunderstorm =>
        IsRaining && !BlizzardActive && Math.Abs(WindSpeedCurrent) >= ThunderMinWindThreshold;
    public bool IsWindyDay =>
        !IsRaining && Cycle != null && !Cycle.IsNight &&
        Cycle.Minutes >= 288.0 && Cycle.Minutes <= 1152.0 &&
        Math.Abs(WindSpeedTarget) >= ThunderMinWindThreshold;
    private bool HasSufficientSandstormWind() => Math.Abs(WindSpeedCurrent) >= 0.6f;

    private float _windCounterTicks = 1800f;
    private float _extremeWindCounterTicks = 20f;
    private float _sandstormTimeLeftTicks;
    private float _sandstormSeverityEventTicks;
    private float _lightningSpeed;
    private float _lightningDecay = 0.02f;
    private float _thunderDelayTicks;
    private float _thunderDistance;
    private bool _thunderSkipSound;
    private bool _blizzardForcedForTest;
    private bool _playerInSnowBiome;
    private float _snowBiomeScanTimer;
    // Vanilla Main.cloudBGActive / cloudBGAlpha overcast background state.
    private const int CloudBgHourTicks = 3600;
    private const int CloudBgDayTicks = 86400;
    private float _cloudBgActiveTicks;
    public float CloudBackgroundAlpha { get; private set; }
    public float CloudBackgroundActiveTicks => _cloudBgActiveTicks;
    public bool CloudBackgroundActive => CloudBackgroundAlpha > 0f;

    private CanvasLayer _weatherCanvas = null!;
    private WeatherOverlay _weatherOverlay = null!;

    private void BuildWeatherAtmosphere()
    {
        // Stable zero initial wind keeps deterministic screenshots; automatic
        // weather evolves it with vanilla targets/limits once enabled.
        WindSpeedCurrent = 0f;
        WindSpeedTarget = 0f;
        _windCounterTicks = GD.RandRange(900, 2700);
        _extremeWindCounterTicks = GD.RandRange(10, 30);
        // WorldGen.FinishSetup cloudBGActive = -genRand.Next(8640, 86400).
        int delay = 8640 + (int)(WorldPlan.HashSeed(WorldPlan.Seed, 0xC10Du) % 77760u);
        _cloudBgActiveTicks = -delay;
        CloudBackgroundAlpha = 0f;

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
    }

    public void StartSandstorm()
    {
        SandstormHappening = true;
        _sandstormTimeLeftTicks = GD.RandRange(
            (int)SandstormDurationMinimumTicks, (int)SandstormDurationMaximumTicks);
        ChangeSandstormSeverityIntentions();
    }

    public void StopSandstorm()
    {
        SandstormHappening = false;
        _sandstormTimeLeftTicks = 0f;
        ChangeSandstormSeverityIntentions();
    }

    private void ChangeSandstormSeverityIntentions()
    {
        if (SandstormHappening)
        {
            SandstormIntendedSeverity = 0.4f + GD.Randf();
        }
        else if (GD.RandRange(0, 2) == 0)
        {
            SandstormIntendedSeverity = 0f;
        }
        else
        {
            SandstormIntendedSeverity = GD.Randf() * 0.3f;
        }
    }

    /// <summary>Deterministic / showcase controls for the weather simulation.</summary>
    public void SetWindForTest(float current, float target)
    {
        WindSpeedCurrent = Mathf.Clamp(current, -1.25f, 1.25f);
        WindSpeedTarget = Mathf.Clamp(target, -WindMaxAbs, WindMaxAbs);
    }

    public void SetBlizzardForTest(bool active)
    {
        _blizzardForcedForTest = active;
        UpdateBlizzardState(0f);
    }

    private void UpdateBlizzardState(float dt)
    {
        _snowBiomeScanTimer -= dt;
        if (_snowBiomeScanTimer <= 0f || dt <= 0f)
        {
            _snowBiomeScanTimer = 0.5f;
            var main = MainScene;
            var player = main?.Player;
            var terrain = main?.Terrain;
            if (player != null && terrain != null && GodotObject.IsInstanceValid(player))
            {
                Vector3 local = terrain.ToLocal(player.GlobalPosition);
                _playerInSnowBiome =
                    BiomeDetector.GetGenerationBiome(local.X, local.Z) == "Snow";
            }
            else
            {
                _playerInSnowBiome = false;
            }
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
        UpdateSandstorm(ticks, automatic);
        UpdateCloudBackground(ticks);
        if (automatic)
        {
            TryScheduleLightning(ticks);
        }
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
        float factor = Mathf.Max(1f, 1f + 4f * (IsRaining ? 1f : 0f));
        if (_cloudBgActiveTicks > 0f)
        {
            if (_cloudBgActiveTicks > 1f)
                _cloudBgActiveTicks -= ticks / factor;
            if (_cloudBgActiveTicks < 1f)
                _cloudBgActiveTicks = 1f;
            if (_cloudBgActiveTicks <= 1f && GD.Randf() < ticks / (7200f * factor))
                _cloudBgActiveTicks = -GD.RandRange(CloudBgHourTicks * 4, CloudBgDayTicks * 4);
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
        CloudBackgroundAlpha = Mathf.Clamp(CloudBackgroundAlpha - 0.0005f * ticks, 0f, 1f);
    }

    /// <summary>Deterministic test/showcase hook for cloudBGActive and cloudBGAlpha.</summary>
    public void SetCloudBackgroundForTest(float activeTicks, float alpha)
    {
        _cloudBgActiveTicks = activeTicks;
        CloudBackgroundAlpha = Mathf.Clamp(alpha, 0f, 1f);
    }

    private void AdvanceWindTargets(float ticks)
    {
        _windCounterTicks -= ticks;
        _extremeWindCounterTicks -= ticks;
        if (_windCounterTicks > 0f)
        {
            ClampWindTarget();
            return;
        }
        float previousSign = WindSpeedTarget < 0f ? -1f : 1f;
        int mode = GD.RandRange(0, 3);
        if (mode == 0)
            WindSpeedTarget += GD.RandRange(-25, 25) * 0.001f;
        else if (mode <= 1)
            WindSpeedTarget += GD.RandRange(-50, 50) * 0.001f;
        else
            WindSpeedTarget += GD.RandRange(-100, 100) * 0.001f;

        if (_extremeWindCounterTicks <= 0f)
        {
            _windCounterTicks = GD.RandRange(900, 2700);
            _extremeWindCounterTicks = GD.RandRange(10, 30);
            if (GD.RandRange(0, 29) < 13)
            {
                if (GD.RandRange(0, 1) == 0)
                {
                    WindSpeedTarget = 0f;
                    _windCounterTicks = GD.RandRange(7200, 28800);
                }
                else
                {
                    WindSpeedTarget = GD.RandRange(-200, 200) * 0.001f;
                }
            }
            else if (GD.RandRange(0, 19) < 13)
            {
                WindSpeedTarget = GD.RandRange(-400, 400) * 0.001f;
            }
            else
            {
                WindSpeedTarget = GD.RandRange(-850, 850) * 0.001f;
            }
            if (Math.Abs(WindSpeedTarget) > 0.3f)
                _extremeWindCounterTicks += GD.RandRange(5, 10);
            if (Math.Abs(WindSpeedTarget) > 0.5f)
                _extremeWindCounterTicks += GD.RandRange(10, 20);
            if (Math.Abs(WindSpeedTarget) > 0.7f)
                _extremeWindCounterTicks += GD.RandRange(15, 30);
        }
        else
        {
            _windCounterTicks = GD.RandRange(900, 2700);
        }
        if (GD.RandRange(0, 2) != 0 &&
            ((previousSign < 0f && WindSpeedTarget > 0f) ||
             (previousSign > 0f && WindSpeedTarget < 0f)))
            WindSpeedTarget *= -1f;
        ClampWindTarget();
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

    private void UpdateSandstorm(float ticks, bool automatic)
    {
        if (SandstormHappening)
        {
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
            float chance = ticks / denominator;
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
        SandstormSeverity = Mathf.MoveToward(
            SandstormSeverity, SandstormIntendedSeverity,
            SandstormSeverityStepPerTick * ticks);
    }

    private void TryScheduleLightning(float ticks)
    {
        if (!IsThunderstorm || _lightningSpeed > 0f || LightningFlash > 0f || _thunderDelayTicks > 0f)
            return;
        float maxRaining = 1f;
        float minTicks = 600f;
        float maxTicks = 1600f;
        if (maxRaining > 0.8f) { minTicks *= 0.6f; maxTicks *= 0.8f; }
        if (maxRaining > 0.7f) { minTicks *= 0.7f; maxTicks *= 0.9f; }
        float absWind = Math.Abs(WindSpeedTarget);
        if (absWind > 0.7f) { minTicks *= 0.6f; maxTicks *= 0.8f; }
        if (absWind > 0.6f) { minTicks *= 0.7f; maxTicks *= 0.9f; }
        if (absWind > 0.5f) { minTicks *= 0.8f; maxTicks *= 0.95f; }
        int roll = GD.RandRange((int)minTicks, Math.Max((int)minTicks + 1, (int)maxTicks));
        float factored = roll * (1f - maxRaining + 1f) / 2f *
            (1f - WindSpeedTarget + 1f) / 2f;
        int chanceDenominator = Math.Max(1, (int)factored);
        if (GD.Randf() < ticks / chanceDenominator)
            TriggerLightning(instant: false, skipSound: false);
    }

    private void TriggerLightning(bool instant, bool skipSound)
    {
        if (GD.RandRange(0, 2) == 0)
            _thunderDelayTicks = GD.RandRange(1, 30);
        else if (GD.RandRange(0, 1) == 0)
            _thunderDelayTicks = GD.RandRange(31, 120);
        else
            _thunderDelayTicks = GD.RandRange(11, 60);
        _thunderDistance = _thunderDelayTicks;
        _lightningDecay = (float)GD.RandRange(0.008f, 0.058f);
        _lightningSpeed = (float)GD.RandRange(0.05f, 0.1f);
        _thunderSkipSound = skipSound;
        LightningBoltVisible = true;
        if (instant)
        {
            _lightningSpeed = 0.2f;
            _thunderDelayTicks = 1f;
            _thunderDistance = 0f;
        }
    }

    public void TriggerLightningForTest(bool instant = true)
    {
        TriggerLightning(instant, skipSound: false);
    }

    private void UpdateWeatherVisuals(float dt)
    {
        if (_weatherOverlay == null) return;
        UpdateBlizzardState(dt);
        float ticks = dt * 60f;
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
            }
        }
        _weatherOverlay.Size = GetViewport().GetVisibleRect().Size;
        _weatherOverlay.Tick(dt);
    }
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
    public bool HasBlackoutPostProcess => BlackoutOverlayAlpha > 0.001f;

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
        bool blizzard = Manager.BlizzardActive;
        bool sandstorm = !blizzard && (Manager.SandstormHappening || Manager.SandstormSeverity > 0.01f);
        bool windy = !blizzard && Manager.IsWindyDay && !sandstorm;
        bool slimeRain = Manager.IsSlimeRain;
        bool eclipse = Manager.IsSolarEclipse || Manager.EclipseLight > 0.001f;
        bool party = Manager.IsPartyActive;
        EclipseOverlayAlpha = Mathf.Clamp(Manager.EclipsePostProcessDarkness, 0f, 1f);
        BloodMoonOverlayAlpha = Mathf.Clamp(Manager.BloodMoonPostProcessAlpha, 0f, 1f);
        BlackoutOverlayAlpha = Mathf.Clamp(Manager.BlackoutPostProcessAlpha, 0f, 1f);
        _mistPhase += dt * 0.55f;
        int targetSand = sandstorm
            ? Mathf.RoundToInt(Mathf.Clamp(Manager.SandstormSeverity, 0f, 1f) * 190f)
            : 0;
        int targetWind = windy ? 72 : 0;
        int targetSnow = blizzard ? 170 : 0;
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
            p.Position += p.Velocity * dt;
            if (p.Kind == 1)
                p.Velocity.Y += Mathf.Sin(_windPhase * 2.6f + p.Position.X * 0.01f) * 12f * dt;
            else if (p.Kind == 2)
            {
                p.Position.X += Mathf.Sin(_windPhase * 3.1f + p.Sub * 1.7f + p.Position.Y * 0.01f) * 34f * dt;
                p.Velocity.Y += 30f * dt;
            }
            bool remove = p.Kind == 0
                ? (p.Position.X < -80f || p.Position.X > viewport.X + 80f ||
                   p.Position.Y > viewport.Y + 80f)
                : p.Kind == 1
                    ? (p.Position.X < -60f || p.Position.X > viewport.X + 60f)
                    : (p.Position.Y > viewport.Y + 70f ||
                       p.Position.X < -90f || p.Position.X > viewport.X + 90f);
            if (remove) _particles.RemoveAt(i);
        }
        bool hasVisuals = blizzard || sandstorm || windy || slimeRain || eclipse || party ||
            BloodMoonOverlayAlpha > 0.001f || BlackoutOverlayAlpha > 0.001f ||
            _skySlimes.Count > 0 || _partyBalloons.Count > 0 ||
            Manager.LightningFlash > 0.001f || _particles.Count > 0;
        if (hasVisuals || _hadVisuals)
            QueueRedraw();
        _hadVisuals = hasVisuals;
    }

    private void SpawnSandParticle(Vector2 viewport, float windSign, float windAbs)
    {
        float severity = Mathf.Clamp(Manager?.SandstormSeverity ?? 0f, 0f, 1f);
        float x = windSign > 0f
            ? (float)GD.RandRange(-60f, viewport.X)
            : (float)GD.RandRange(0f, viewport.X + 60f);
        float y = (float)GD.RandRange(0f, viewport.Y);
        if (GD.Randf() < 0.2f)
            x = windSign > 0f ? -25f : viewport.X + 25f;
        Color baseColor = SandstormPalette[GD.RandRange(0, SandstormPalette.Length - 1)];
        var color = new Color(baseColor.R, baseColor.G, baseColor.B,
            baseColor.A * (float)GD.RandRange(0.55f, 0.95f));
        float speedX = windSign * (240f + 480f * windAbs + 220f * severity) *
            (float)GD.RandRange(0.8, 1.25);
        _particles.Add(new WeatherParticle
        {
            DustId = 268,
            Sub = GD.RandRange(0, 2),
            Kind = 0,
            Position = new Vector2(x, y),
            Velocity = new Vector2(speedX, (float)GD.RandRange(25f, 95f)),
            Scale = (float)GD.RandRange(1.4, 3.0) * (0.7f + 0.5f * severity),
            Alpha = (float)GD.RandRange(0.5, 0.92),
            Tint = color,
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
        if (Manager.BlizzardActive)
        {
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(0.68f, 0.8f, 0.96f, 0.22f));
        }
        else if (severity > 0.001f)
        {
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(0.78f, 0.63f, 0.4f, severity * 0.38f));
        }
        if (_dust != null)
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
        if (flash > 0.001f)
        {
            DrawRect(new Rect2(Vector2.Zero, viewport),
                new Color(0.9f, 0.94f, 1f, flash * 0.55f));
            if (Manager.LightningBoltVisible && flash > 0.2f)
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
