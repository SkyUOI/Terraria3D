using Godot;

namespace Terraria3D;

public partial class DayCycle : Node
{
    // One real second advances the world by one minute, measured from midnight.
    public double Minutes { get; private set; } = 495;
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

    private DirectionalLight3D _light;
    private ProceduralSkyMaterial _sky;
    private AudioStreamPlayer _day, _night;
    private bool _audioEnabled;

    /// <summary>0 = day track, 1 = night track (tracks selection even in headless runs).</summary>
    public int ActiveMusicIndex { get; private set; }

    // External atmosphere overrides driven by WorldEventManager & depth layer
    public bool BloodMoonActive { get; set; }
    public bool RainActive { get; set; }
    public bool BossActive { get; set; }
    public bool TimeFrozen { get; set; }
    public float TimeSpeedMultiplier { get; set; } = 1f;
    public DepthLayer CurrentDepth { get; set; } = DepthLayer.Surface;

    public override void _Ready()
    {
        _light = GetNode<DirectionalLight3D>("../DirectionalLight3D");
        _sky = (ProceduralSkyMaterial)GetNode<WorldEnvironment>("../WorldEnvironment").Environment.Sky.SkyMaterial;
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
            Minutes = (Minutes + delta * TimeSpeedMultiplier) % 1440;
        UpdateBiome((float)delta);
        UpdateSky();
        bool playNightTrack = IsNight || BossActive || CurrentDepth >= DepthLayer.Underground;
        ActiveMusicIndex = playNightTrack ? 1 : 0;
        Fade(_day, !playNightTrack, (float)delta);
        Fade(_night, playNightTrack, (float)delta);
    }

    private void Fade(AudioStreamPlayer player, bool active, float delta)
    {
        if (player == null) return;
        if (!_audioEnabled)
        {
            // Headless runs keep the selected track state without starting audio
            // playbacks that can race engine shutdown.
            player.VolumeLinear = active ? 0.45f : 0f;
            return;
        }
        if (active && !player.Playing) player.Play();
        player.VolumeLinear = Mathf.MoveToward(player.VolumeLinear, active ? 0.45f : 0, delta * 0.3f);
        if (!active && player.VolumeLinear < 0.0001f) player.Stop();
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
        _light.RotationDegrees = new Vector3(-phase * 180, -65, 0);
        _light.LightEnergy = altitude * (IsNight ? 0.13f : (RainActive ? 0.72f : 1.15f)) * depthDim;
        Color baseLight = IsNight
            ? (BloodMoonActive ? new Color("ff5c6c") : new Color("9cbcff"))
            : new Color("ffad69").Lerp(Colors.White, altitude);
        if (CurrentDepth == DepthLayer.Underworld)
            baseLight = new Color("ff6e3a");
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

        _sky.SkyTopColor = skyTop;
        _sky.SkyHorizonColor = skyHor;
        _sky.GroundHorizonColor = skyHor;
        _sky.GroundBottomColor = new Color("080d1d").Lerp(new Color("555664"), daylight);
    }
}
