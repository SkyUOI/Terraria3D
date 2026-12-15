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

    public override void _Ready()
    {
        _light = GetNode<DirectionalLight3D>("../DirectionalLight3D");
        _sky = (ProceduralSkyMaterial)GetNode<WorldEnvironment>("../WorldEnvironment").Environment.Sky.SkyMaterial;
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

    public override void _Process(double delta)
    {
        Minutes = (Minutes + delta) % 1440;
        UpdateSky();
        Fade(_day, !IsNight, (float)delta);
        Fade(_night, IsNight, (float)delta);
    }

    private static void Fade(AudioStreamPlayer player, bool active, float delta)
    {
        if (player == null) return;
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
        _light.RotationDegrees = new Vector3(-phase * 180, -65, 0);
        _light.LightEnergy = altitude * (IsNight ? 0.13f : 1.15f);
        _light.LightColor = IsNight ? new Color("9cbcff") : new Color("ffad69").Lerp(Colors.White, altitude);
        _sky.SkyTopColor = new Color("050921").Lerp(new Color("367de1"), daylight);
        _sky.SkyHorizonColor = new Color("19264b").Lerp(new Color("c4eaff"), daylight)
            .Lerp(new Color("ff9561"), twilight);
        _sky.GroundHorizonColor = _sky.SkyHorizonColor;
        _sky.GroundBottomColor = new Color("080d1d").Lerp(new Color("555664"), daylight);
    }
}
