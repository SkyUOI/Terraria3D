using System.Collections.Generic;
using Godot;
using Terraria3D.achievements;
using Terraria3D.audio;
using Terraria3D.world;

namespace Terraria3D;

public partial class DayCycle : Node
{
    // One real second advances the world by one minute, measured from midnight.
    public double Minutes { get; private set; } = 495;
    public int DayCount { get; private set; }
    public int MoonPhase { get; private set; }
    /// <summary>Vanilla Main.moonType 0..8 (worldgen rand.Next(9)); selects the
    /// Moon_0..8 texture and HorizonHelper moon color palette entry.</summary>
    public int MoonType { get; private set; }
    private static readonly Color[] MoonTypeColors =
    {
        new(230f / 255f, 235f / 255f, 255f / 255f, 1f),
        new(250f / 255f, 235f / 255f, 160f / 255f, 1f),
        new(230f / 255f, 255f / 255f, 230f / 255f, 1f),
        new(160f / 255f, 240f / 255f, 255f / 255f, 1f),
        new(180f / 255f, 255f / 255f, 255f / 255f, 1f),
        new(230f / 255f, 255f / 255f, 230f / 255f, 1f),
        new(255f / 255f, 180f / 255f, 255f / 255f, 1f),
        new(255f / 255f, 200f / 255f, 180f / 255f, 1f),
        new(225f / 255f, 180f / 255f, 255f / 255f, 1f),
    };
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

    /// <summary>Test hook: set the clock without touching sky nodes.</summary>
    internal void SetMinutesForTest(double minutes)
    {
        Minutes = ((minutes % 1440) + 1440) % 1440;
    }

    /// <summary>Set vanilla moon phase 0..7 (wrapping; also used to restore save/snapshot state).</summary>
    public void SetMoonPhase(int phase)
    {
        MoonPhase = ((phase % 8) + 8) % 8;
    }

    /// <summary>Test hook: set vanilla moon phase 0..7 (0 Full .. 4 Empty).</summary>
    public void SetMoonPhaseForTest(int phase) => SetMoonPhase(phase);

    /// <summary>Vanilla Main.moonType is chosen once at worldgen (rand.Next(9)).
    /// 3D worlds deterministically derive the same 0..8 style from WorldPlan.Seed.</summary>
    private int DeterministicMoonType() =>
        (int)(WorldPlan.HashSeed(WorldPlan.Seed, 0x9E37u) % 9u);

    public void SetMoonType(int type)
    {
        MoonType = ((type % 9) + 9) % 9;
        _backdrop?.SetMoonStyle(MoonType);
    }

    public void SetMoonTypeForTest(int type)
    {
        SetMoonType(type);
        UpdateSky();
    }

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
    /// <summary>Main.UpdateAudio Moon Lord countdown music gain applied to legacy/music-box tracks.</summary>
    public float MoonLordDuckGain { get; private set; } = 1f;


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
    /// <summary>Vanilla Main.ColorOfTheSkies for current time/biome/weather (surface tint).</summary>
    public Color ColorOfTheSkies { get; private set; } = Colors.White;
    /// <summary>ColorOfTheSkies before AuroraSky.ModifyTileColor(0.08f), for parity tests.</summary>
    public Color UnmodifiedColorOfTheSkies { get; private set; } = Colors.White;
    /// <summary>Vanilla Main.tileColor = ApplyColorOfTheSkiesToTiles(ColorOfTheSkies).</summary>
    public Color TileColor => WeatherOverlay.ComputeTileColorFromSkies(ColorOfTheSkies);
    /// <summary>NextHorizonRenderer.CloudsEnd HorizonClouds UseColor(tileColor):
    /// (day ? sunColor : moonColor) with AuroraSky.ModifyTileColor(..., 1f).</summary>
    public Color HorizonCloudTint { get; private set; } = Colors.White;
    public float HorizonCloudStrength { get; private set; }
    public TerrariaSkyBackdrop? SkyBackdrop => _backdrop;
    public string ActiveVisualBiome => _currentVisualBiome;

    private Environment _environment = null!;
    private TerrariaSkyBackdrop? _backdrop;
    private string _currentVisualBiome = "Forest";
    private bool _postProcessApplied;
    private bool _lastPostProcessAny;
    private float _lastBloodBlend = -1f;
    private float _lastEclipseBlend = -1f;
    private float _lastBlackoutBlend = -1f;
    private Color _lastHazeColor = new(-1f, -1f, -1f, -1f);
    private float _lastHazeStart = -1f;
    private float _lastHazeEnd = -1f;
    private float _lastHazeStrength = -1f;
    private float _lastFarSun = -1f;
    private float _lastWindSpeed = float.NaN;
    private int _lastLightingMode = -1;

    public override void _Ready()
    {
        _light = GetNode<DirectionalLight3D>("../DirectionalLight3D");
        var worldEnv = GetNode<WorldEnvironment>("../WorldEnvironment");
        _sky = (ProceduralSkyMaterial)worldEnv.Environment.Sky.SkyMaterial;
        _environment = worldEnv.Environment;
        // Vanilla Terraria renders direct sRGB pixel colors without filmic ACES desaturation.
        _environment.TonemapMode = Environment.ToneMapper.Linear;
        _backdrop = new TerrariaSkyBackdrop { Name = "TerrariaSkyBackdrop" };
        AddChild(_backdrop);
        MoonType = DeterministicMoonType();
        _backdrop.SetMoonStyle(MoonType);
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

    public string GetVisualBiomeAt(Vector2I column)
    {
        if (WorldPlan.IsInOceanBandVoxelX(column.X))
            return "Ocean";
        string gen = BiomeDetector.GetGenerationBiome(column.X, column.Y);
        if (WorldPlan.HardmodeActive && gen == "Forest" && column.X > 36 && column.Y < -12)
            return "Hallow";
        return gen;
    }

    public void ForceVisualBiomeForTest(string biome)
    {
        _currentVisualBiome = string.IsNullOrEmpty(biome) ? "Forest" : biome;
        _target = _currentVisualBiome switch
        {
            "Corruption" => Vector3.Right,
            "Crimson" => Vector3.Up,
            "Jungle" => Vector3.Back,
            _ => Vector3.Zero,
        };
        _influence = _target;
        UpdateSky(snapBackdrop: true);
    }

    private void UpdateBiome(float delta)
    {
        if (GetParent() is not Main { Player: { } player, Terrain: { } terrain }) return;
        var voxel = terrain.ToLocal(player.GlobalPosition).Floor();
        var column = new Vector2I((int)voxel.X, (int)voxel.Z);
        if (_sample != column)
        {
            // Several biomes share voxel IDs. Use the same X/Z field as generation
            // and ease across borders until local biome tile counts are available.
            string surfaceBiome = GetSurfaceBiome(column);
            _currentVisualBiome = GetVisualBiomeAt(column);
            _target = surfaceBiome switch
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

    private static Color ScaleRgb(Color c, float factor) =>
        new(c.R * factor, c.G * factor, c.B * factor, c.A);

    /// <summary>
    /// Vanilla Main.SetBackColor -> Main.ColorOfTheSkies (day/night gradient, cloudAlpha
    /// darkening, biome influences, moon-phase minimal light, blood moon, eclipse, Remix
    /// override and lightning flash), used by SandstormSky/BlizzardSky overlays.
    /// </summary>
    private Color ComputeColorOfTheSkies(float cloudAlpha, float rainAtmo, float eclipse)
    {
        bool dayTime = !IsNight;
        double vt = dayTime
            ? (Minutes - 270.0) * 60.0
            : (Minutes >= 1170.0 ? Minutes - 1170.0 : Minutes + 270.0) * 60.0;
        Color c = Colors.White;
        if (dayTime)
        {
            if (vt < 13500.0)
            {
                float n = (float)(vt / 13500.0);
                c = new Color((n * 230f + 25f) / 255f, (n * 220f + 35f) / 255f,
                    (n * 220f + 35f) / 255f, 1f);
            }
            if (vt > 45900.0)
            {
                float n = (float)(1.0 - (vt / 54000.0 - 0.85) * 6.666666666666667);
                c = new Color((n * 200f + 35f) / 255f, (n * 85f + 35f) / 255f,
                    (n * 135f + 35f) / 255f, 1f);
            }
            else if (vt > 37800.0)
            {
                float n = (float)(1.0 - (vt / 54000.0 - 0.7) * 6.666666666666667);
                c = new Color((n * 20f + 235f) / 255f, (n * 135f + 120f) / 255f,
                    (n * 85f + 170f) / 255f, 1f);
            }
        }
        else if (BloodMoonActive)
        {
            float n = vt < 16200.0
                ? (float)(1.0 - vt / 16200.0)
                : (float)((vt / 32400.0 - 0.5) * 2.0);
            c = new Color((40f - n * 40f + 35f) / 255f, (n * 20f + 15f) / 255f,
                (n * 20f + 15f) / 255f, 1f);
        }
        else if (vt < 16200.0)
        {
            float n = (float)(1.0 - vt / 16200.0);
            float g = (n * 30f + 5f) / 255f;
            c = new Color(g, g, g, 1f);
        }
        else
        {
            float n = (float)((vt / 32400.0 - 0.5) * 2.0);
            c = new Color((n * 20f + 5f) / 255f, (n * 30f + 5f) / 255f,
                (n * 30f + 5f) / 255f, 1f);
        }

        if (cloudAlpha > 0f)
        {
            float f = Mathf.Clamp(1f - cloudAlpha * 0.9f * rainAtmo, 0f, 1f);
            c = ScaleRgb(c, f);
        }
        float graveyard = GetParent() is Main { Graveyard: { } graveyardSystem }
            ? graveyardSystem.VisualIntensity
            : 0f;
        if (graveyard > 0f)
            c = ScaleRgb(c, 1f - graveyard * 0.6f);

        const float floor = 15f / 255f;
        float evil = _influence.X, blood = _influence.Y, jungle = _influence.Z;
        if (evil > 0f)
        {
            c = new Color(
                Mathf.Max(floor, c.R - 90f * evil * c.R / 255f),
                Mathf.Max(floor, c.G - 140f * evil * c.G / 255f),
                Mathf.Max(floor, c.B - 70f * evil * c.B / 255f), 1f);
        }
        if (blood > 0f)
        {
            c = new Color(
                Mathf.Max(floor, c.R - 40f * blood * c.G / 255f),
                Mathf.Max(floor, c.G - 110f * blood * c.G / 255f),
                Mathf.Max(floor, c.B - 140f * blood * c.B / 255f), 1f);
        }
        if (jungle > 0f)
        {
            c = new Color(
                Mathf.Max(floor, c.R - 40f * jungle * c.R / 255f),
                Mathf.Clamp(c.G, floor, 1f),
                Mathf.Max(floor, c.B - 70f * jungle * c.B / 255f), 1f);
        }

        // Vanilla MoonPhase enum: 0 Full=19, 1/7 ThreeQuarters=17, 2/6 Half=15, 3/5 Quarter=13, 4 Empty=11.
        float minimalLight = MoonPhase switch
        {
            0 => 19f,
            1 or 7 => 17f,
            2 or 6 => 15f,
            3 or 5 => 13f,
            _ => 11f,
        } / 255f;
        c = new Color(Mathf.Max(c.R, minimalLight), Mathf.Max(c.G, minimalLight),
            Mathf.Max(c.B, minimalLight), 1f);
        if (BloodMoonActive)
        {
            const float bloodFloor = 25f / 255f;
            c = new Color(Mathf.Max(c.R, bloodFloor), Mathf.Max(c.G, bloodFloor),
                Mathf.Max(c.B, bloodFloor), 1f);
        }
        if (eclipse > 0.001f)
        {
            c = new Color(
                Mathf.Max(c.R * (1f - 0.925f * eclipse), 20f / 255f),
                Mathf.Max(c.G * (1f - 0.96f * eclipse), 10f / 255f),
                Mathf.Max(c.B * (1f - 1f * eclipse), 0f), 1f);
        }
        if (WorldPlan.RemixTerrainActive)
            c = new Color(1f / 255f, 1f / 255f, 1f / 255f, 1f);
        // Vanilla Main.SetBackColor: HorizonRenderer.ModifyHorizonLight then
        // AuroraSky.ModifyTileColor(ref bgColorToSet, 0.08f) before ColorOfTheSkies.
        Color baseSkies = c;
        if (GetParent() is Main { WorldEvents: { } events })
            c = events.ApplyAuroraSkyTileColor(c, 0.08f);
        UnmodifiedColorOfTheSkies = baseSkies;
        UpdateAuroraBlockTileTint(baseSkies, c);
        float lightning = GetParent() is Main { WorldEvents: { } lightningEvents }
            ? Mathf.Clamp(lightningEvents.LightningFlash, 0f, 1f)
            : 0f;
        if (lightning > 0f)
            c = new Color(Mathf.Lerp(c.R, 1f, lightning), Mathf.Lerp(c.G, 1f, lightning),
                Mathf.Lerp(c.B, 1f, lightning), 1f);
        return c;
    }

    /// <summary>Main.ApplyColorOfTheSkiesToTiles + tileColor ratio for 3D block tint.
    /// Baseline (no aurora) maps to ratio 1,1,1; Aurora ModifyTileColor(0.08)
    /// shifts the ratio toward _lastSkyColor exactly as Main.tileColor would.</summary>
    private void UpdateAuroraBlockTileTint(Color baseSkies, Color tintedSkies)
    {
        Color baseTile = WeatherOverlay.ComputeTileColorFromSkies(baseSkies);
        Color tintedTile = WeatherOverlay.ComputeTileColorFromSkies(tintedSkies);
        Color ratio = new(
            Mathf.Clamp(tintedTile.R / Mathf.Max(baseTile.R, 1f / 255f), 0f, 4f),
            Mathf.Clamp(tintedTile.G / Mathf.Max(baseTile.G, 1f / 255f), 0f, 4f),
            Mathf.Clamp(tintedTile.B / Mathf.Max(baseTile.B, 1f / 255f), 0f, 4f),
            1f);
        BlockPalette.SetTileColorTint(ratio);
    }

    /// <summary>Vanilla HorizonHelper.GetMoonColor: MoonColors[Main.moonType] with
    /// pumpkin moon (255,225,180), snow/frost moon (220,220,255), then DrunkWorld
    /// override (255,255,255) in vanilla order.</summary>
    private Color GetVanillaMoonColor()
    {
        int type = Mathf.Clamp(MoonType, 0, MoonTypeColors.Length - 1);
        Color color = MoonTypeColors[type];
        bool pumpkin = GetParent() is Main { WorldEvents: { PumpkinMoonActive: true } };
        bool snow = GetParent() is Main { WorldEvents: { FrostMoonActive: true } };
        if (pumpkin) color = new Color(255f / 255f, 225f / 255f, 180f / 255f, 1f);
        if (snow) color = new Color(220f / 255f, 220f / 255f, 255f / 255f, 1f);
        if (WorldPlan.DrunkWorld)
            color = Colors.White;
        return color;
    }

    public Color VanillaMoonColorForTest => GetVanillaMoonColor();

    /// <summary>HorizonHelper.GetCelestialBodyColors + NextHorizonRenderer.CloudsEnd:
    /// sunColor=(255,246,204); moonColor=MoonColors[0]*(abs(4-phase)/4), then
    /// AuroraSky.ModifyTileColor(color, 1f); strength = visibility*max(sunset,sunrise)
    /// (night floor celestialVisibility*0.15) * (1-cloudBGAlpha).</summary>
    private void ComputeHorizonCloudTint(float cloudAlpha, float rainAtmo, float eclipse,
        float cloudBgAlpha, out Color tint, out float strength)
    {
        bool dayTime = !IsNight;
        Color sunColor = new(255f / 255f, 246f / 255f, 204f / 255f, 1f);
        Color moonBase = GetVanillaMoonColor();
        float moonStrength = Mathf.Clamp(Mathf.Abs(4f - MoonPhase) / 4f, 0f, 1f);
        Color moonColor = new(moonBase.R * moonStrength, moonBase.G * moonStrength,
            moonBase.B * moonStrength, 1f);
        Color baseColor = dayTime ? sunColor : moonColor;
        tint = GetParent() is Main { WorldEvents: { } events }
            ? events.ApplyAuroraSkyTileColor(baseColor, 1f)
            : baseColor;

        float timeTicks = dayTime
            ? (float)((Minutes - 270.0) * 60.0)
            : (float)((Minutes >= 1170.0 ? Minutes - 1170.0 : Minutes + 270.0) * 60.0);
        float celestialVisibility = dayTime
            ? Mathf.Clamp(timeTicks / 3600f, 0f, 1f) *
              Mathf.Clamp((54000f - timeTicks) / 1800f, 0f, 1f)
            : Mathf.Clamp(timeTicks / 3600f, 0f, 1f) *
              Mathf.Clamp((32400f - timeTicks) / 1800f, 0f, 1f);
        float dens = Mathf.Clamp(1f - cloudAlpha, 0f, 1f);
        float atmoFactor = Mathf.Clamp(rainAtmo, 0f, 1f) * dens * dens;
        float sunrise = atmoFactor;
        float sunset = atmoFactor;
        if (dayTime)
        {
            sunrise *= Mathf.Clamp(timeTicks / 2700f, 0f, 1f) *
                Mathf.Clamp((10800f - timeTicks) / 7200f, 0f, 1f);
            float sunsetIn = Mathf.Clamp((timeTicks - 43200f) / 7200f, 0f, 1f);
            float sunsetOut = Mathf.Clamp((54000f - timeTicks) / 3600f, 0f, 1f);
            sunset *= sunsetIn * sunsetOut * sunsetOut;
            if (eclipse > 0.001f)
            {
                sunrise = 0f;
                sunset = 0f;
            }
        }
        else
        {
            sunrise = 0f;
            sunset = 0f;
        }
        float num = Mathf.Max(sunset, sunrise) * celestialVisibility;
        if (!dayTime) num = Mathf.Max(num, celestialVisibility * 0.15f);
        num *= Mathf.Clamp(1f - cloudBgAlpha, 0f, 1f);
        strength = Mathf.Clamp(num, 0f, 1f);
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
            AdvanceTime(delta * TimeSpeedMultiplier);
        UpdateBiome((float)delta);
        UpdatePostProcess((float)delta);
        UpdateSky((float)delta);
        bool playNightTrack = IsNight || BossActive || CurrentDepth >= DepthLayer.Underground;
        UpdateMusic(playNightTrack, (float)delta);
    }

    private bool PlayerSurvivedNight()
    {
        if (GetParent() is not Main main) return true;
        return main.Player == null || !main.Player.IsDead;
    }

    /// <summary>
    /// Advances the world clock and returns the number of dawns crossed.
    /// Vanilla Main.UpdateTime increments moonPhase and fires
    /// AchievementsHelper.NotifyProgressionEvent(1) when night ends at 4:30 AM (Minute 270).
    /// </summary>
    internal int AdvanceTime(double advance)
    {
        double previous = Minutes;
        double rawNext = previous + advance;
        int dawns = 0;
        if (advance > 0.0)
        {
            int beforeDawn = (int)System.Math.Floor((previous - 270.0) / 1440.0);
            int afterDawn = (int)System.Math.Floor((rawNext - 270.0) / 1440.0);
            dawns = afterDawn - beforeDawn;
            if (dawns > 0)
            {
                DayCount += dawns;
                MoonPhase = (MoonPhase + dawns) % 8;
                if (PlayerSurvivedNight())
                    VanillaAchievementTriggers.NotifyDawn(true);
            }
        }
        Minutes = ((rawNext % 1440.0) + 1440.0) % 1440.0;
        return dawns;
    }

    internal int AdvanceTimeForTest(double advance) => AdvanceTime(advance);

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
        bool any = blood > 0.001f || eclipse > 0.001f || blackout > 0.001f;
        if (_postProcessApplied && !any && !_lastPostProcessAny && GameSettings.LightingMode == _lastLightingMode)
            return;
        if (_postProcessApplied && any == _lastPostProcessAny &&
            Mathf.IsEqualApprox(blood, _lastBloodBlend) &&
            Mathf.IsEqualApprox(eclipse, _lastEclipseBlend) &&
            Mathf.IsEqualApprox(blackout, _lastBlackoutBlend) &&
            GameSettings.LightingMode == _lastLightingMode)
            return;
        _postProcessApplied = true;
        _lastPostProcessAny = any;
        _lastBloodBlend = blood;
        _lastEclipseBlend = eclipse;
        _lastBlackoutBlend = blackout;
        float dark = Mathf.Max(eclipse, blackout);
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
        ApplyIngameLightingMode();
    }

    private void ApplyIngameLightingMode()
    {
        int mode = GameSettings.LightingMode;
        _lastLightingMode = mode;
        if (mode == 3) return; // Color (default) keeps the event/base color grade.
        (float sat, float bright, float contrast) = mode switch
        {
            0 => (0.12f, 1.15f, 1.10f), // White
            1 => (0.65f, 1.00f, 1.22f), // Retro
            _ => (1.45f, 1.08f, 1.15f), // Trippy
        };
        _environment.AdjustmentEnabled = true;
        _environment.AdjustmentSaturation = Mathf.Clamp(_environment.AdjustmentSaturation * sat, 0f, 2f);
        _environment.AdjustmentBrightness = Mathf.Clamp(_environment.AdjustmentBrightness * bright, 0f, 2f);
        _environment.AdjustmentContrast = Mathf.Clamp(_environment.AdjustmentContrast * contrast, 0f, 2f);
    }

    /// <summary>Re-apply event + IngameOptions lighting/background state immediately.</summary>
    public void ApplyIngameOptionsNow()
    {
        _postProcessApplied = false;
        ApplyPostProcess();
        if (_backdrop != null)
            _backdrop.Visible = GameSettings.BackgroundEnabled;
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

    private static void ApplyEquipped(IEnumerable<items.ItemStack> slots, ref int cue, ref bool silence)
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
        // Vanilla Main.UpdateAudio multiplies all music, including music boxes and
        // legacy DayCycle tracks, by the Moon Lord impending-doom countdown gain.
        MoonLordDuckGain = SoundManager.ComputeMoonLordCountdownGain(GetParent() as Main);
        var (cue, silence) = ScanMusicBoxes();
        // SceneMetrics applies the local player's equipment after the world scan.
        if (GetParent() is Main { Player: { } player })
        {
            ApplyEquipped(player.Equipment.EnumerateActiveAccessories(), ref cue, ref silence);
            for (int i = 0; i < player.Equipment.VanityAccessories.Length; i++)
            {
                if (!player.Equipment.IsAccessorySlotUsable(i)) continue;
                ApplyEquipped([player.Equipment.VanityAccessories[i]], ref cue, ref silence);
            }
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
        bool routedBySoundManager = cue < 0 &&
            GetParent() is Main { SoundManagerNode: { AutoMusicRouting: true } } mainWithSound &&
            entities.npcs.PartyGirlMusicSwap.Find(mainWithSound)?.SwapActive != true;
        Fade(_day, ref _dayFade, 1, track, fadeOutTime, delta, routedBySoundManager, MoonLordDuckGain);
        Fade(_night, ref _nightFade, 3, track, fadeOutTime, delta, routedBySoundManager, MoonLordDuckGain);
        Fade(_graveyard, ref _graveyardFade, 53, track, fadeOutTime, delta, routedBySoundManager, MoonLordDuckGain);
        Fade(_box, ref _boxFade, cue, track, fadeOutTime, delta, false, MoonLordDuckGain);
        Fade(_outgoingBox, ref _outgoingFade, _outgoingCue, track, fadeOutTime, delta, false, MoonLordDuckGain);
        if (_outgoingBox != null && !_outgoingBox.Playing) ReleaseOutgoing();
    }

    private void ReleaseOutgoing()
    {
        if (_outgoingBox == null) return;
        StopTrack(_outgoingBox);
        _outgoingBox.QueueFree();
        _outgoingBox = null;
    }

    internal void MuteLegacyTracks()
    {
        if (_day != null && GodotObject.IsInstanceValid(_day)) _day.VolumeLinear = 0f;
        if (_night != null && GodotObject.IsInstanceValid(_night)) _night.VolumeLinear = 0f;
        if (_graveyard != null && GodotObject.IsInstanceValid(_graveyard)) _graveyard.VolumeLinear = 0f;
    }

    // LegacyAudioSystem.UpdateCommonTrack and Main's per-cue volume corrections.
    private void Fade(AudioStreamPlayer? player, ref float fade, int cue, int track, float fadeOutTime, float delta, bool muteOutput = false, float moonLordDuckGain = 1f)
    {
        if (player == null) return;
        if (MusicGain <= 0) fade = 0;
        else fade = Mathf.MoveToward(fade, cue == track ? 1 : 0, (cue == track ? delta : fadeOutTime) * 60 * 0.005f);
        float correction = cue switch { >= 62 and <= 88 => 0.9f, 52 => 1.15f, _ => 1f };
        player.VolumeLinear = muteOutput ? 0f : 0.45f * MusicGain * moonLordDuckGain * fade * correction;
        if (!_audioEnabled) return;
        if (fade > 0 && !player.Playing) player.Play();
        if (fade <= 0 && player.Playing) player.Stop();
    }

    private void UpdateSky(float delta = 0f, bool snapBackdrop = false)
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
        // Vanilla Main.SetBackColor / DrawSunAndMoon: cloudAlpha darkens sky/celestial
        // colors by (1 - cloudAlpha * 0.9 * atmo) and (1 - cloudAlpha * 1.5 * atmo).
        float cloudAlpha = GetParent() is Main { WorldEvents: { } weatherEvents }
            ? Mathf.Clamp(weatherEvents.CloudAlpha, 0f, 1f)
            : (RainActive ? 1f : 0f);
        // Vanilla Main.atmo (UpdateAtmosphereTransparencyToSkyColor): continuous
        // row-based surface transparency maintained by WorldEventManager; fall back
        // to the local depth approximation only when no weather manager is present.
        float rainAtmo = GetParent() is Main { WorldEvents: { } atmoEvents }
            ? Mathf.Clamp(atmoEvents.CurrentRainAtmo, 0f, 1f)
            : (CurrentDepth == DepthLayer.Surface ? 1f : 0.15f);
        float rainDim = Mathf.Clamp(1f - cloudAlpha * 0.9f * rainAtmo, 0f, 1f);
        ColorOfTheSkies = ComputeColorOfTheSkies(cloudAlpha, rainAtmo, eclipse);
        _light.RotationDegrees = new Vector3(-phase * 180, -65, 0);
        _light.LightEnergy = altitude *
            (IsNight ? 0.085f : Mathf.Lerp(1.08f, 0.78f, cloudAlpha)) * depthDim *
            eclipseDim * blackoutDim;
        Color baseLight = IsNight
            ? (BloodMoonActive ? new Color("ff5c6c") : new Color("6c8cd8"))
            : new Color("ffd1a3").Lerp(Colors.White, Mathf.Pow(Mathf.Clamp(altitude, 0f, 1f), 0.65f));
        if (CurrentDepth == DepthLayer.Underworld)
            baseLight = new Color("ff7848");
        if (eclipse > 0.001f)
            baseLight = baseLight.Lerp(new Color(1f, 0.5f, 0.28f), eclipse * 0.75f);
        _light.LightColor = baseLight;

        // Calibrated directly to vanilla Background_0.png (#352bf3 zenith -> #84aaf8 horizon).
        Color skyTop = new Color("050921").Lerp(new Color("3a4df4"), daylight);
        Color skyHor = new Color("152147").Lerp(new Color("82a9f9"), daylight).Lerp(new Color("ff9a62"), twilight);
        skyTop = BiomeSky(skyTop);
        skyHor = BiomeSky(skyHor);
        if (BloodMoonActive && IsNight)
        {
            skyTop = new Color("2a050b");
            skyHor = new Color("6e121e");
        }
        else if (CurrentDepth == DepthLayer.Underworld)
        {
            skyTop = new Color("210806");
            skyHor = new Color("7a1c0e");
        }
        if (cloudAlpha > 0.001f && !(BloodMoonActive && IsNight))
        {
            float rainTint = 0.52f * cloudAlpha * rainAtmo;
            skyTop = skyTop.Lerp(new Color("4c5c75"), rainTint);
            skyHor = skyHor.Lerp(new Color("77879e"), rainTint);
        }
        skyTop = ScaleRgb(skyTop, rainDim);
        skyHor = ScaleRgb(skyHor, rainDim);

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
        Color groundBottom = new Color("080d1d").Lerp(new Color("4c6f5e"), daylight);
        if (cloudAlpha > 0.001f)
            groundBottom = ScaleRgb(groundBottom, rainDim);
        if (eclipse > 0.001f)
            groundBottom = ScaleRgb(groundBottom, 1f - 0.8f * eclipse);
        _sky.GroundBottomColor = groundBottom;

        // Drive the 360-degree vanilla Terraria sky backdrop (clouds, sun/moon, stars, biome horizons).
        Color skyTint = BiomeSky(Colors.White);
        if (cloudAlpha > 0.001f)
            skyTint = skyTint.Lerp(new Color(0.62f, 0.68f, 0.78f), 0.45f * cloudAlpha * rainAtmo);
        skyTint = ScaleRgb(skyTint, rainDim);
        if (eclipse > 0.001f)
            skyTint = new Color(
                Mathf.Max(skyTint.R * (1f - 0.925f * eclipse), 20f / 255f),
                Mathf.Max(skyTint.G * (1f - 0.96f * eclipse), 10f / 255f),
                Mathf.Max(skyTint.B * (1f - 1.0f * eclipse), 0f));

        Color panoTint = new Color(0.14f, 0.16f, 0.24f).Lerp(Colors.White, daylight);
        panoTint = BiomeSky(panoTint);
        if (twilight > 0.001f)
            panoTint = panoTint.Lerp(new Color(1.0f, 0.78f, 0.62f), twilight * 0.42f);
        if (BloodMoonActive && IsNight)
            panoTint = new Color(0.45f, 0.12f, 0.16f);
        else if (cloudAlpha > 0.001f)
            panoTint = panoTint.Lerp(new Color(0.64f, 0.70f, 0.78f), 0.40f * cloudAlpha * rainAtmo);
        if (CurrentDepth == DepthLayer.Underworld)
            panoTint = new Color(1.0f, 0.92f, 0.86f);
        panoTint = ScaleRgb(panoTint, rainDim);
        if (eclipse > 0.001f)
            panoTint = ScaleRgb(panoTint, 1f - 0.78f * eclipse);

        Color cloudColor = new Color(0.22f, 0.26f, 0.38f).Lerp(Colors.White, daylight);
        cloudColor = BiomeSky(cloudColor);
        if (twilight > 0.001f)
            cloudColor = cloudColor.Lerp(new Color(1.0f, 0.76f, 0.60f), twilight * 0.55f);
        if (BloodMoonActive && IsNight)
            cloudColor = new Color(0.62f, 0.16f, 0.20f);
        else if (cloudAlpha > 0.001f)
            cloudColor = cloudColor.Lerp(new Color(0.55f, 0.60f, 0.68f), 0.55f * cloudAlpha * rainAtmo);
        cloudColor = ScaleRgb(cloudColor, rainDim);
        if (eclipse > 0.001f)
            cloudColor = ScaleRgb(cloudColor, 1f - 0.75f * eclipse);

        Color celestialColor = IsNight
            ? (BloodMoonActive ? new Color(1.0f, 0.35f, 0.38f) : new Color(0.95f, 0.97f, 1.0f))
            : new Color(1.0f, 0.88f, 0.66f).Lerp(Colors.White, Mathf.Clamp(altitude * 1.4f, 0f, 1f));
        if (eclipse > 0.001f && !IsNight)
            celestialColor = new Color(0.28f, 0.18f, 0.12f);
        float celestialDim = Mathf.Clamp(1f - cloudAlpha * 1.5f * rainAtmo, 0f, 1f);
        celestialColor = new Color(celestialColor.R * celestialDim, celestialColor.G * celestialDim,
            celestialColor.B * celestialDim, celestialDim);

        // Place the visual Sun/Moon along the sky arc matching DirectionalLight3D direction.
        Vector3 celestialDir = _light != null && _light.IsInsideTree()
            ? _light.GlobalBasis.Z.Normalized()
            : new Vector3(0.25f, 0.68f, -0.68f).Normalized();
        if (celestialDir.Y < -0.15f)
            celestialDir = new Vector3(celestialDir.X, -celestialDir.Y, celestialDir.Z);

        float windSpeed = GetParent() is Main { WorldEvents: { } events } ? events.WindSpeedCurrent : 0f;
        float cloudBgAlpha = GetParent() is Main { WorldEvents: { } bgEvents } ? bgEvents.CloudBackgroundAlpha : 0f;
        ComputeHorizonCloudTint(cloudAlpha, rainAtmo, eclipse, cloudBgAlpha,
            out Color horizonCloudTint, out float horizonCloudStrength);
        HorizonCloudTint = horizonCloudTint;
        HorizonCloudStrength = horizonCloudStrength;
        _backdrop?.UpdateAtmosphere(
            delta,
            _currentVisualBiome,
            CurrentDepth,
            Minutes,
            IsNight,
            MoonPhase,
            daylight,
            twilight,
            skyTint,
            panoTint,
            cloudColor,
            celestialColor,
            celestialDir,
            RainActive,
            BloodMoonActive,
            eclipse,
            windSpeed,
            cloudBgAlpha,
            snapBackdrop);
        _backdrop?.SetHorizonCloudTint(HorizonCloudTint, HorizonCloudStrength);
        _backdrop?.SetMoonStyle(MoonType);

        // Sync seamless shader-space aerial haze & flora wind across all voxel materials.
        Color hazeColor = CurrentDepth switch
        {
            DepthLayer.Underground => new Color(0.05f, 0.045f, 0.055f),
            DepthLayer.Cavern => new Color(0.015f, 0.015f, 0.02f),
            DepthLayer.Underworld => new Color(0.32f, 0.08f, 0.05f),
            _ => _currentVisualBiome switch
            {
                "Desert" => skyHor.Lerp(new Color("dfd5ab"), 0.55f * daylight),
                "Snow" => skyHor.Lerp(new Color("a8cdf4"), 0.45f * daylight),
                "Corruption" => skyHor.Lerp(new Color("4f467a"), 0.45f * daylight),
                "Crimson" => skyHor.Lerp(new Color("6e3f44"), 0.40f * daylight),
                "Ocean" => skyHor.Lerp(new Color("3e6fe0"), 0.35f * daylight),
                _ => skyHor,
            },
        };
        float hazeStrength = CurrentDepth switch
        {
            DepthLayer.Underground => 0.48f,
            DepthLayer.Cavern => 0.62f,
            DepthLayer.Underworld => 0.55f,
            _ => 0.48f,
        };
        float hazeStart = CurrentDepth == DepthLayer.Surface ? 44f : 26f;
        float hazeEnd = CurrentDepth == DepthLayer.Surface ? 98f : 62f;
        float farSun = CurrentDepth == DepthLayer.Surface ? 1f : 0f;
        if (hazeColor != _lastHazeColor ||
            !Mathf.IsEqualApprox(hazeStart, _lastHazeStart) ||
            !Mathf.IsEqualApprox(hazeEnd, _lastHazeEnd) ||
            !Mathf.IsEqualApprox(hazeStrength, _lastHazeStrength) ||
            !Mathf.IsEqualApprox(farSun, _lastFarSun))
        {
            _lastHazeColor = hazeColor;
            _lastHazeStart = hazeStart;
            _lastHazeEnd = hazeEnd;
            _lastHazeStrength = hazeStrength;
            _lastFarSun = farSun;
            BlockPalette.SetHorizonFog(hazeColor, hazeStart, hazeEnd, hazeStrength, farSun);
        }
        float tileWind = GameSettings.TilesSwayInWind ? windSpeed : 0f;
        if (float.IsNaN(_lastWindSpeed) || !Mathf.IsEqualApprox(tileWind, _lastWindSpeed))
        {
            _lastWindSpeed = tileWind;
            BlockPalette.SetWindSpeed(tileWind);
        }
        if (_backdrop != null && _backdrop.Visible != GameSettings.BackgroundEnabled)
            _backdrop.Visible = GameSettings.BackgroundEnabled;
    }
}
