using System;
using Godot;

namespace Terraria3D.audio;

/// <summary>
/// Pooled SFX playback manager wired to Terraria sounds in <c>resources/sounds/</c>.
/// Uses a fixed ring buffer of <see cref="AudioStreamPlayer"/> nodes so rapid hits, mining, and pickups
/// never allocate leaking nodes or clip channels.
/// </summary>
public partial class SoundManager : Node
{
    private const int PoolSize = 12;
    private readonly AudioStreamPlayer[] _pool = new AudioStreamPlayer[PoolSize];
    private int _cursor;
    private bool _audioEnabled;

    public static SoundManager? Instance { get; private set; }
    public int PlayedCount { get; private set; }

    public override void _Ready()
    {
        base._Ready();
        Instance = this;
        _audioEnabled = DisplayServer.GetName() != "headless";
        string bus = AudioServer.GetBusIndex("Effects") >= 0 ? "Effects" : "Master";
        for (int i = 0; i < PoolSize; i++)
        {
            var p = new AudioStreamPlayer { Name = $"SfxChannel_{i}", Bus = bus };
            AddChild(p);
            _pool[i] = p;
        }
    }

    public override void _ExitTree()
    {
        // Stop and release pooled playbacks before the tree/audio server shuts down so
        // scene changes and process exits do not leave AudioStreamPlayback references.
        foreach (var p in _pool)
        {
            if (!GodotObject.IsInstanceValid(p)) continue;
            p.Stop();
            p.Stream = null;
        }
        if (Instance == this) Instance = null;
        base._ExitTree();
    }

    public void PlaySound(string soundName, float volumeDb = -4f, float pitchJitter = 0.08f)
    {
        if (string.IsNullOrEmpty(soundName)) return;
        PlayedCount++;
        // Headless test/server runs keep the pool silent: there is no listener, and
        // skipping playback avoids audio-thread teardown races at process exit.
        if (!_audioEnabled) return;
        var stream = LocalAssets.Sound(soundName);
        if (stream == null) return;

        var ch = _pool[_cursor];
        _cursor = (_cursor + 1) % PoolSize;
        if (!GodotObject.IsInstanceValid(ch)) return;

        ch.Stream = stream;
        ch.VolumeDb = volumeDb;
        ch.PitchScale = 1f + (float)GD.RandRange(-pitchJitter, pitchJitter);
        ch.Play();
    }

    public static void Play(string soundName, float volumeDb = -4f, float pitchJitter = 0.08f) =>
        Instance?.PlaySound(soundName, volumeDb, pitchJitter);

    public static void PlayDig(string blockId)
    {
        string snd = blockId switch
        {
            "Stone" or "CopperOre" or "IronOre" or "SilverOre" or "GoldOre" or "CobaltOre" or "PalladiumOre" or "MythrilOre" or "OrichalcumOre" or "AdamantiteOre" or "TitaniumOre" or "Meteorite" or "MeteoriteBrick" or "Hellstone" or "Obsidian" => $"Tink_{GD.RandRange(0, 2)}",
            "Grass" or "Leaves" => "Grass",
            _ => $"Dig_{GD.RandRange(0, 2)}",
        };
        Play(snd, -5f, 0.1f);
    }

    public static void PlaySwing() => Play("Item_1", -6f, 0.08f);
    public static void PlayBow() => Play("Item_5", -5f, 0.08f);
    public static void PlayMagic() => Play("Item_8", -5f, 0.1f);
    public static void PlayNpcHit() => Play("NPC_Hit_1", -4f, 0.1f);
    public static void PlayNpcKill() => Play("NPC_Killed_1", -3f, 0.08f);
    public static void PlayPlayerHit() => Play("Player_Hit_0", -3f, 0.06f);
    public static void PlayBossRoar() => Play("Roar_0", -1f, 0.04f);
    public static void PlayGrab() => Play("Grab", -6f, 0.08f);
    public static void PlayCoins() => Play("Coins", -5f, 0.06f);
    public static void PlayDoubleJump() => Play("Double_Jump", -5f, 0.06f);
    public static void PlaySplash() => Play("Splash_0", -5f, 0.08f);
    public static void PlayDoor(bool open) => Play(open ? "Door_Opened" : "Door_Closed", -5f, 0.05f);
}
