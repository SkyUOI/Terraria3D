using Godot;

namespace Terraria3D;

public partial class DayCycle : Node
{
    // One real second advances the world by one minute, measured from midnight.
    public double Minutes { get; private set; } = 495;
    public int DayCount { get; private set; }
    public int MoonPhase { get; private set; }
    public bool IsNight => Minutes < 270 || Minutes >= 1170;
    public string FormattedClock
    {
        get
        {
            int total = ((int)Minutes % 1440 + 1440) % 1440;
            int h24 = total / 60;
            int m = total % 60;
            string ampm = h24 >= 12 ? "PM" : "AM";
            int h12 = h24 % 12;
            if (h12 == 0) h12 = 12;
            return $"{h12:D2}:{m:D2} {ampm}";
        }
    }
    public void SetMinutes(double minutes)
    {
        Minutes = ((minutes % 1440) + 1440) % 1440;
        UpdateSky();
    }

    /// <summary>Set vanilla moon phase 0..7 (wrapping; also used to restore save/snapshot state).</summary>
    public void SetMoonPhase(int phase)
    {
        MoonPhase = ((phase % 8) + 8) % 8;
    }

    /// <summary>Test hook: set vanilla moon phase 0..7 (0 = new moon, 4 = full moon).</summary>
    public void SetMoonPhaseForTest(int phase) => SetMoonPhase(phase);

    private DirectionalLight3D _light;
    internal float SunEnergy => _light?.LightEnergy ?? 0f;
    private ProceduralSkyMaterial _sky;
    private AudioStreamPlayer _day, _night;
    private AudioStreamPlayer? _graveyard;
    private bool _audioEnabled;
    private AudioStreamPlayer? _box, _outgoingBox;
    private float _silenceTicks;
    private float _dayFade, _nightFade, _graveyardFade, _boxFade, _outgoingFade;
    private int _outgoingCue;
    public int ActiveBoxCue { get; private set; } = -1;
    public float MusicGain => 1f - Mathf.Pow(_silenceTicks / 240f, 2);


    /// <summary>0 = day, 1 = night. Other tracks use the vanilla music cue.</summary>
    public int ActiveMusicIndex { get; private set; }

    // External atmosphere overrides driven by WorldEventManager & depth layer
    public bool BloodMoonActive { get; set; }
    public bool RainActive { get; set; }
    public bool BossActive { get; set; }
    public bool TimeFrozen { get; set; }
    public float TimeSpeedMultiplier { get; set; } = 1f;
    public DepthLayer CurrentDepth { get; set; } = DepthLayer.Surface;

    /// <summary>Vanilla Main.eclipseLight (0..1) supplied by WorldEventManager.TickEclipse.</summary>
    public float SolarEclipseLight { get; set; }

    // Smoothed event post-processing intensities (used by environment fog/adjustments and
    // the screen-space WeatherOverlay) so blood moon red fog, eclipse darkening and the
    // Torch God blackout are real visible 3D/post effects rather than status flags alone.
    public float BloodMoonFogBlend { get; private set; }
    public float EclipseDarknessBlend { get; private set; }
    public float BlackoutBlend { get; private set; }
    public bool PostProcessFogActive => _environment?.FogEnabled == true;
    public Color PostProcessFogColor => _environment?.FogLightColor ?? Colors.Transparent;
    public float PostProcessFogDensity => _environment?.FogDensity ?? 0f;
    public float PostProcessBrightness => _environment?.AdjustmentBrightness ?? 1f;
    public float CurrentSunEnergy => _light?.LightEnergy ?? 0f;
    public Color SkyTopColorForTest => _sky?.SkyTopColor ?? Colors.Black;
    public Color SkyHorizonColorForTest => _sky?.SkyHorizonColor ?? Colors.Black;

    private Environment _environment = null!;

    public override void _Ready()
    {
        _light = GetNode<DirectionalLight3D>("../DirectionalLight3D");
        var worldEnv = GetNode<WorldEnvironment>("../WorldEnvironment");
        _sky = (ProceduralSkyMaterial)worldEnv.Environment.Sky.SkyMaterial;
        _environment = worldEnv.Environment;
        _audioEnabled = DisplayServer.GetName() != "headless";
        _day = Track("03 Overworld Day");
        _night = Track("01 Overworld Night");
        UpdateSky();
    }

    private AudioStreamPlayer Track(string title)
    {
        var path = $"res://resources/music/{title}.ogg";
        if (!ResourceLoader.Exists(path)) return null;
        var stream = GD.Load<AudioStreamOggVorbis>(path);
        if (stream == null) return null;
        stream.Loop = true;
        var player = new AudioStreamPlayer { Stream = stream, VolumeLinear = 0, Bus = "Music" };
        AddChild(player);
        return player;
    }

    public override void _ExitTree()
    {
        StopTrack(_day);
        StopTrack(_night);
        StopTrack(_graveyard);
        StopTrack(_box);
        StopTrack(_outgoingBox);
        base._ExitTree();
    }

    private static void StopTrack(AudioStreamPlayer? player)
    {
        if (player == null || !GodotObject.IsInstanceValid(player)) return;
        player.Stop();
        player.Stream = null;
    }

    private Vector3 _influence;
    private Vector2I? _sample;
    private Vector3 _target;

    public string GetSurfaceBiome(Vector2I column) =>
        BiomeDetector.GetGenerationBiome(column.X, column.Y);

    private void UpdateBiome(float delta)
    {
        if (GetParent() is not Main { Player: { } player, Terrain: { } terrain }) return;
        var voxel = terrain.ToLocal(player.GlobalPosition).Floor();
        var column = new Vector2I((int)voxel.X, (int)voxel.Z);
        if (_sample != column)
        {
            // Several biomes share voxel IDs. Use the same X/Z field as generation
            // and ease across borders until local biome tile counts are available.
            _target = GetSurfaceBiome(column) switch
            {
                "Corruption" => Vector3.Right,
                "Crimson" => Vector3.Up,
                "Jungle" => Vector3.Back,
                _ => Vector3.Zero,
            };
            _sample = column;
        }
        _influence = _influence.Lerp(_target, 1 - Mathf.Exp(-delta * 2));
    }

    // Main.cs background RGB reductions at full influence, in normalized color space.
    private Color BiomeSky(Color c)
    {
        if (_influence.IsZeroApprox()) return c;
        var (evil, blood, jungle) = (_influence.X, _influence.Y, _influence.Z);
        const float floor = 15f / 255;
        return new Color(
            Mathf.Max(Mathf.Min(c.R, floor), c.R - (c.R * (90 * evil + 40 * jungle) + c.G * 40 * blood) / 255),
            Mathf.Max(Mathf.Min(c.G, floor), c.G * (1 - (140 * evil + 110 * blood) / 255)),
            Mathf.Max(Mathf.Min(c.B, floor), c.B * (1 - (70 * evil + 140 * blood + 70 * jungle) / 255)));
    }

    public override void _Process(double delta)
    {
        if (!TimeFrozen)
        {
            double previous = Minutes;
            double advance = delta * TimeSpeedMultiplier;
            double rawNext = previous + advance;
            if (advance > 0.0)
            {
                // Vanilla Main.UpdateTime increments moonPhase when night ends at
                // 4:30 AM (Minute 270), not at midnight.
                int beforeDawn = (int)System.Math.Floor((previous - 270.0) / 1440.0);
                int afterDawn = (int)System.Math.Floor((rawNext - 270.0) / 1440.0);
                int dawns = afterDawn - beforeDawn;
                if (dawns > 0)
                {
                    DayCount += dawns;
                    MoonPhase = (MoonPhase + dawns) % 8;
                }
            }
            Minutes = ((rawNext % 1440.0) + 1440.0) % 1440.0;
        }
        UpdateBiome((float)delta);
        UpdatePostProcess((float)delta);
        UpdateSky();
        bool playNightTrack = IsNight || BossActive || CurrentDepth >= DepthLayer.Underground;
        UpdateMusic(playNightTrack, (float)delta);
    }

    private bool IsBlackoutActive()
    {
        if (GetParent() is not Main main) return false;
        return main.TorchGod?.IsEventActive == true || main.Player?.HasBuff("Blackout") == true;
    }

    private void UpdatePostProcess(float dt)
    {
        float targetBloodMoon = BloodMoonActive && IsNight ? 1f : 0f;
        float targetEclipse = Mathf.Clamp(SolarEclipseLight, 0f, 1f);
        float targetBlackout = IsBlackoutActive() ? 1f : 0f;
        BloodMoonFogBlend = Mathf.MoveToward(BloodMoonFogBlend, targetBloodMoon, dt * 1.6f);
        EclipseDarknessBlend = Mathf.MoveToward(EclipseDarknessBlend, targetEclipse, dt * 2.0f);
        BlackoutBlend = Mathf.MoveToward(BlackoutBlend, targetBlackout, dt * 5.0f);
        ApplyPostProcess();
    }

    /// <summary>Deterministic atmosphere stepping for regression tests/screenshots.</summary>
    public void AdvancePostProcessForTest(float seconds)
    {
        if (seconds <= 0f) return;
        UpdatePostProcess(seconds);
        UpdateSky();
    }

    private void ApplyPostProcess()
    {
        if (_environment == null) return;
        float blood = BloodMoonFogBlend;
        float eclipse = EclipseDarknessBlend;
        float blackout = BlackoutBlend;
        float dark = Mathf.Max(eclipse, blackout);
        bool any = blood > 0.001f || eclipse > 0.001f || blackout > 0.001f;
        _environment.FogEnabled = any;
        if (any)
        {
            _environment.FogMode = Environment.FogModeEnum.Exponential;
            float total = Mathf.Max(0.001f, blood + dark);
            Color redFog = new(0.74f, 0.06f, 0.10f);
            Color darkFog = new(0.015f, 0.02f, 0.035f);
            _environment.FogLightColor = new Color(
                (redFog.R * blood + darkFog.R * dark) / total,
                (redFog.G * blood + darkFog.G * dark) / total,
                (redFog.B * blood + darkFog.B * dark) / total);
            _environment.FogLightEnergy = 1.0f;
            _environment.FogDensity = Mathf.Clamp(
                0.011f * blood + 0.010f * eclipse + 0.045f * blackout, 0f, 0.07f);
            _environment.FogSkyAffect = Mathf.Clamp(0.42f * blood + 0.82f * dark, 0f, 1f);
            _environment.FogAerialPerspective = 0.32f * total;
            _environment.AdjustmentEnabled = true;
            _environment.AdjustmentBrightness = Mathf.Clamp(
                1f - 0.12f * eclipse - 0.30f * blackout, 0f, 1f);
            _environment.AdjustmentContrast = 1f + 0.06f * blood;
            _environment.AdjustmentSaturation = Mathf.Clamp(
                1f - 0.12f * eclipse - 0.22f * blackout - 0.03f * blood, 0f, 1f);
        }
        else
        {
            _environment.FogDensity = 0f;
            _environment.FogSkyAffect = 0f;
            _environment.FogAerialPerspective = 0f;
            _environment.AdjustmentEnabled = false;
            _environment.AdjustmentBrightness = 1f;
            _environment.AdjustmentContrast = 1f;
            _environment.AdjustmentSaturation = 1f;
        }
    }

    // Main.GetAreaToLight and SceneMetrics.ScanOnScreenTiles. Extend the horizontal
    // screen radius around the player in X/Z so turning the camera keeps the song.
    // Vanilla scans left to right, top to bottom. Z breaks ties at the same X/Y.
    private (int cue, bool silence) ScanMusicBoxes()
    {
        if (GetParent() is not Main { Player: { } listener } main ||
            !GetTree().HasGroup("playing_music_boxes")) return (-1, false);
        var size = _audioEnabled ? GetViewport().GetVisibleRect().Size : (Vector2)GameSettings.Resolution;
        var range = (size / (2 * 16)).Floor() + Vector2.One;
        var origin = listener.GlobalPosition / Constants.BlockSize;
        bool silence = false;
        int cue = -1;
        Vector3I last = default;
        foreach (var node in GetTree().GetNodesInGroup("playing_music_boxes"))
        {
            if (node is not PlacedHouseItem box || box.GetParent() != main || box.IsQueuedForDeletion()) continue;
            var p = box.VoxelPos;
            var offset = (Vector3)p - origin;
            if (new Vector2(offset.X, offset.Z).LengthSquared() > range.X * range.X ||
                offset.Y > range.Y || offset.Y + 1 < -range.Y) continue;
            if (box.MusicCue == 0) silence = true;
            else if (cue < 0 || p.X > last.X || (p.X == last.X &&
                (p.Y < last.Y || (p.Y == last.Y && p.Z > last.Z))))
            {
                last = p;
                cue = box.MusicCue;
            }
        }
        return (cue, silence);
    }

    private static void ApplyEquipped(items.ItemStack[] slots, ref int cue, ref bool silence)
    {
        foreach (var item in slots)
        {
            if (item == null || item.IsEmpty) continue;
            int equipped = PlacedHouseItem.AccessoryCue(item.ItemId!);
            if (equipped == 0) silence = true;
            if (equipped > 0) cue = equipped;
        }
    }

    private void UpdateMusic(bool night, float delta)
    {
        var (cue, silence) = ScanMusicBoxes();
        // SceneMetrics applies the local player's equipment after the world scan.
        if (GetParent() is Main { Player: { } player })
        {
            ApplyEquipped(player.Equipment.Accessories, ref cue, ref silence);
            ApplyEquipped(player.Equipment.VanityAccessories, ref cue, ref silence);
        }
        // Main._musicSilencerCounter is independent of the selected song.
        _silenceTicks = Mathf.Clamp(_silenceTicks + (silence ? 60 : -60) * delta, 0, 240);
        if (cue != ActiveBoxCue)
        {
            ReleaseOutgoing();
            _outgoingBox = _box;
            _outgoingFade = _boxFade;
            _outgoingCue = ActiveBoxCue;
            _boxFade = 0;
            _box = cue > 0 && cue is not (1 or 3) ? Track($"Music_{cue}") : null;
            ActiveBoxCue = cue;
        }
        // Main.UpdateAudio_DecideOnNewMusic: an active graveyard plays MusicID.Graveyard (53)
        // at surface or underground unless a higher-priority boss/event flag is active.
        bool graveyardMusic = cue < 0 && !BossActive &&
            GetParent() is Main { Graveyard: { ZoneActive: true } };
        if (graveyardMusic && _graveyard == null)
            _graveyard = Track("Music_53");
        int track = cue < 0 ? (graveyardMusic ? 53 : (night ? 3 : 1)) : cue;
        ActiveMusicIndex = track == 1 ? 0 : track == 3 ? 1 : track;
        float current = track == 1 ? _dayFade : track == 3 ? _nightFade : track == 53 ? _graveyardFade : _boxFade;
        // Account for calls that advance several ticks at once.
        float fadeOutTime = Mathf.Max(0, delta - Mathf.Max(0, 0.25f - current) / (60 * 0.005f));
        Fade(_day, ref _dayFade, 1, track, fadeOutTime, delta);
        Fade(_night, ref _nightFade, 3, track, fadeOutTime, delta);
        Fade(_graveyard, ref _graveyardFade, 53, track, fadeOutTime, delta);
        Fade(_box, ref _boxFade, cue, track, fadeOutTime, delta);
        Fade(_outgoingBox, ref _outgoingFade, _outgoingCue, track, fadeOutTime, delta);
        if (_outgoingBox != null && !_outgoingBox.Playing) ReleaseOutgoing();
    }

    private void ReleaseOutgoing()
    {
        if (_outgoingBox == null) return;
        StopTrack(_outgoingBox);
        _outgoingBox.QueueFree();
        _outgoingBox = null;
    }

    // LegacyAudioSystem.UpdateCommonTrack and Main's per-cue volume corrections.
    private void Fade(AudioStreamPlayer? player, ref float fade, int cue, int track, float fadeOutTime, float delta)
    {
        if (player == null) return;
        if (MusicGain <= 0) fade = 0;
        else fade = Mathf.MoveToward(fade, cue == track ? 1 : 0, (cue == track ? delta : fadeOutTime) * 60 * 0.005f);
        float correction = cue switch { >= 62 and <= 88 => 0.9f, 52 => 1.15f, _ => 1f };
        player.VolumeLinear = 0.45f * MusicGain * fade * correction;
        if (!_audioEnabled) return;
        if (fade > 0 && !player.Playing) player.Play();
        if (fade <= 0 && player.Playing) player.Stop();
    }

    private void UpdateSky()
    {
        float time = (float)Minutes;
        float phase = IsNight ? ((time + 270) % 1440) / 540 : (time - 270) / 900;
        float altitude = Mathf.Sin(phase * Mathf.Pi);
        float daylight = Mathf.SmoothStep(-45, 45, Mathf.Min(time - 270, 1170 - time));
        float twilight = 4 * daylight * (1 - daylight);
        float depthDim = CurrentDepth switch
        {
            DepthLayer.Underground => 0.35f,
            DepthLayer.Cavern => 0.14f,
            DepthLayer.Underworld => 0.25f,
            _ => 1f,
        };
        float eclipse = Mathf.Clamp(SolarEclipseLight, 0f, 1f);
        float blackout = Mathf.Clamp(BlackoutBlend, 0f, 1f);
        float eclipseDim = 1f - 0.50f * eclipse;
        float blackoutDim = 1f - 0.75f * blackout;
        _light.RotationDegrees = new Vector3(-phase * 180, -65, 0);
        _light.LightEnergy = altitude * (IsNight ? 0.13f : (RainActive ? 0.72f : 1.15f)) * depthDim *
            eclipseDim * blackoutDim;
        Color baseLight = IsNight
            ? (BloodMoonActive ? new Color("ff5c6c") : new Color("9cbcff"))
            : new Color("ffad69").Lerp(Colors.White, altitude);
        if (CurrentDepth == DepthLayer.Underworld)
            baseLight = new Color("ff6e3a");
        if (eclipse > 0.001f)
            baseLight = baseLight.Lerp(new Color(1f, 0.5f, 0.28f), eclipse * 0.75f);
        _light.LightColor = baseLight;

        Color skyTop = new Color("050921").Lerp(new Color("367de1"), daylight);
        Color skyHor = new Color("19264b").Lerp(new Color("c4eaff"), daylight).Lerp(new Color("ff9561"), twilight);
        skyTop = BiomeSky(skyTop);
        skyHor = BiomeSky(skyHor);
        if (BloodMoonActive && IsNight)
        {
            skyTop = new Color("2a050b");
            skyHor = new Color("6e121e");
        }
        else if (RainActive)
        {
            skyTop = skyTop.Lerp(new Color("445163"), 0.55f);
            skyHor = skyHor.Lerp(new Color("6d7b8c"), 0.55f);
        }
        else if (CurrentDepth == DepthLayer.Underworld)
        {
            skyTop = new Color("210806");
            skyHor = new Color("7a1c0e");
        }

        // Main.cs eclipseLight: R*(1-0.925L), G*(1-0.96L), B*(1-1.0L) with brightness floors.
        if (eclipse > 0.001f)
        {
            float rF = 1f - 0.925f * eclipse;
            float gF = 1f - 0.96f * eclipse;
            float bF = 1f - 1.0f * eclipse;
            Color EclipseTone(Color c) => new(
                Mathf.Max(c.R * rF, 20f / 255f), Mathf.Max(c.G * gF, 10f / 255f),
                Mathf.Max(c.B * bF, 0f), 1f);
            skyTop = EclipseTone(skyTop);
            skyHor = EclipseTone(skyHor);
        }

        _sky.SkyTopColor = skyTop;
        _sky.SkyHorizonColor = skyHor;
        _sky.GroundHorizonColor = skyHor;
        Color groundBottom = new Color("080d1d").Lerp(new Color("555664"), daylight);
        if (eclipse > 0.001f)
            groundBottom *= 1f - 0.8f * eclipse;
        _sky.GroundBottomColor = groundBottom;
    }
}
