using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.entities.bosses;

namespace Terraria3D;

/// <summary>
/// Old One's Army lane portal (vanilla NPC 549, AI_106, NPC.cs 34623-34689).
/// Spawns on both sides of the Eternia Crystal Stand and marks where Etherian enemies enter.
/// Fixed-60Hz pure state in Dd2LanePortal.Ai106.cs.
/// </summary>
public partial class Dd2LanePortal : Node3D
{
    public const float PixelWorldSize = 0.025f;
    public bool LeftGate { get; set; }
    /// <summary>Client-side visual mirror driven by host world snapshots.</summary>
    public bool IsNetworkProxy { get; set; }

    private Node3D? _model3d;
    private OmniLight3D? _portalGlow;
    private float _clock;
    private Ai106State _ai106State;
    private Ai106Events _ai106Events;
    private float _ai106Accumulator;
    private int _idleSoundHandle = -1;
    private bool _ai106FinalDeath;

    public int Ai106Ai0 => (int)_ai106State.Ai0;
    public int Ai106Ai1 => (int)_ai106State.Ai1;
    public int Ai106Ai2 => (int)_ai106State.Ai2;
    public int Ai106LocalAI0 => (int)_ai106State.LocalAI0;
    public float Ai106Scale => _ai106State.Scale;
    public bool Ai106DontTakeDamage => _ai106State.DontTakeDamage;
    public int Ai106TicksProcessed { get; private set; }
    public int Ai106MonsterSpawnEvents { get; private set; }
    public int Ai106MonstersSpawned { get; private set; }
    public int Ai106OpenSoundCount { get; private set; }
    public int Ai106IdleLoopStartCount { get; private set; }
    public float Ai106LastIdleLoopVolume { get; private set; }
    public bool Ai106IdleLoopActive =>
        _idleSoundHandle >= 0 && SoundManager.Instance?.IsTrackedLoopedSoundActive(_idleSoundHandle) == true;
    public bool IsAi106Closing => _ai106State.Ai1 == 1f;
    public bool IsAi106Active => _ai106State.Ai1 == 0f && !IsNetworkProxy;
    public Ai106State Ai106Snapshot => _ai106State;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("dd2_lane_portal");
        AddToGroup("dd2_portal");
        var raw = LocalAssets.RawImage("NPC_549");
        float frameH = raw == null ? 204f : raw.GetHeight() / 8f;
        var sprite = new Hd2dSprite
        {
            Name = "PortalSprite",
            SpriteName = "NPC_549",
            TotalFrames = 8,
            IdleFrame = 0,
            WalkStartFrame = 0,
            WalkFrameCount = 8,
            AnimationFps = 10f,
            PixelWorldSize = PixelWorldSize,
            BottomOffsetY = 0f,
            AlwaysAnimate = true,
        };
        AddChild(sprite);
        _model3d = BossModel3D.AttachPartModel(this, "DD2LanePortal", 1.20f);
        if (_model3d != null)
        {
            _model3d.Position = new Vector3(0f, 2.74f, 0f);
            sprite.SuppressMesh = true;
        }
        _portalGlow = new OmniLight3D
        {
            Name = "PortalGlow",
            Position = new Vector3(0f, frameH * PixelWorldSize * 0.5f, 0f),
            LightColor = new Color(0.62f, 0.28f, 1f),
            LightEnergy = 1.7f,
            OmniRange = 10f,
            ShadowEnabled = false,
        };
        AddChild(_portalGlow);
        _ai106State = CreateAi106State(LeftGate);
        _ai106Events = default;
        _ai106Accumulator = 0f;
    }

    public override void _ExitTree()
    {
        StopAi106IdleLoop();
        base._ExitTree();
    }

    /// <summary>Called by AI_105 portal creation (NewNPC type 549 with ai2=0 left / 1 right).</summary>
    public void BeginAi106FromSpawn(bool leftGate)
    {
        LeftGate = leftGate;
        _ai106State = CreateAi106State(leftGate);
        _ai106Accumulator = 0f;
        _ai106FinalDeath = false;
        Ai106TicksProcessed = 0;
        Ai106MonsterSpawnEvents = 0;
        Ai106MonstersSpawned = 0;
        Ai106OpenSoundCount = 0;
        Ai106IdleLoopStartCount = 0;
        Ai106LastIdleLoopVolume = 0f;
        Scale = Vector3.One;
    }

    /// <summary>Vanilla StartVictoryScene / AI_105 failure start closes both portals (ai1=1, ai0=0).</summary>
    public void BeginAi106Close()
    {
        if (IsNetworkProxy || _ai106FinalDeath) return;
        _ai106State = BeginAi106Close(_ai106State);
    }

    /// <summary>Test helper: advance the active portal close sequence to its death tick.</summary>
    public bool CompleteAi106CloseForTest()
    {
        if (IsNetworkProxy || _ai106FinalDeath || _ai106State.Ai1 != 1f) return false;
        _ai106State.Ai0 = Ai106CloseTick - 1f;
        StepAi106RuntimeTick();
        return true;
    }

    /// <summary>Test helper: run N fixed 60 Hz runtime ticks immediately.</summary>
    public void AdvanceAi106TicksForTest(int ticks)
    {
        for (int i = 0; i < ticks && !_ai106FinalDeath && !IsQueuedForDeletion(); i++)
            StepAi106RuntimeTick();
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        if (IsNetworkProxy || _ai106FinalDeath) return;
        _ai106Accumulator += (float)delta * 60f;
        int steps = (int)_ai106Accumulator;
        if (steps <= 0) return;
        _ai106Accumulator -= steps;
        if (steps > 8) steps = 8;
        for (int i = 0; i < steps; i++)
        {
            if (_ai106FinalDeath || IsQueuedForDeletion()) return;
            StepAi106RuntimeTick();
        }
    }

    private void StepAi106RuntimeTick()
    {
        var main = GetTree()?.CurrentScene as Main;
        var events = main?.WorldEvents;
        var ctx = new Ai106Context
        {
            EnemySpawningIsOnHold = events == null ||
                events.ActiveInvasion != "OldOnesArmy" ||
                events.OldOnesArmyEnemySpawningIsOnHold,
            LaneSpawnRate = events?.OldOnesArmyLaneSpawnRate ?? 60,
            CrystalExists = AnyEterniaCrystalActive(),
            IsServerSide = main?.Network?.IsClient != true,
            IdleSoundActive = Ai106IdleLoopActive,
        };
        var ev = _ai106Events;
        _ai106State = StepAi106Portal(_ai106State, ctx, ref ev);
        _ai106Events = ev;
        Ai106TicksProcessed++;
        ApplyAi106Events(ev);
        ApplyAi106Visuals(ev);
    }

    private bool AnyEterniaCrystalActive()
    {
        var tree = GetTree();
        if (tree == null) return false;
        foreach (Node node in tree.GetNodesInGroup("eternia_crystal"))
        {
            if (node is EterniaCrystal crystal && GodotObject.IsInstanceValid(crystal) &&
                !crystal.IsQueuedForDeletion() && !crystal.IsDead)
                return true;
        }
        return false;
    }

    private void ApplyAi106Events(Ai106Events ev)
    {
        if (ev.OpenSound)
        {
            if (SoundManager.PlayTrackedSoundIdStyle("DD2_EtherianPortalOpen", GlobalPosition))
                Ai106OpenSoundCount++;
        }
        if (ev.IdleLoopStart)
        {
            if (_idleSoundHandle < 0 || SoundManager.Instance?.IsTrackedLoopedSoundActive(_idleSoundHandle) != true)
                _idleSoundHandle = SoundManager.PlayTrackedLoopedSoundIdStyle(
                    "DD2_EtherianPortalIdleLoop", GlobalPosition);
            Ai106IdleLoopStartCount++;
        }
        if (ev.UpdateIdleLoopVolume)
        {
            Ai106LastIdleLoopVolume = ev.IdleLoopVolume;
            if (Ai106IdleLoopActive)
                SoundManager.Instance?.SetTrackedSoundVolumeScale(_idleSoundHandle, ev.IdleLoopVolume);
        }
        if (ev.SpawnMonster)
        {
            Ai106MonsterSpawnEvents++;
            var main = GetTree()?.CurrentScene as Main;
            if (main?.WorldEvents?.TrySpawnDd2EnemyFromPortal(ev.LeftGate) == true)
                Ai106MonstersSpawned++;
        }
        if (ev.FinishDeath)
        {
            _ai106FinalDeath = true;
            StopAi106IdleLoop();
            if (!IsQueuedForDeletion())
                QueueFree();
        }
    }

    private void ApplyAi106Visuals(Ai106Events ev)
    {
        if (_portalGlow != null)
            _portalGlow.Visible = ev.LightActive;
        if (!IsNetworkProxy && ev.ScaleChanged)
            Scale = Vector3.One * Mathf.Max(Ai106MinScale, _ai106State.Scale);
    }

    private void StopAi106IdleLoop()
    {
        if (_idleSoundHandle >= 0)
        {
            SoundManager.Instance?.StopTrackedSound(_idleSoundHandle);
            _idleSoundHandle = -1;
        }
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        if (_model3d == null || !GodotObject.IsInstanceValid(_model3d)) return;
        _clock += (float)delta;
        float pulse = 1f + Mathf.Sin(_clock * 3.2f) * 0.035f;
        _model3d.Scale = new Vector3(1.20f * pulse, 1.20f * (2f - pulse), 1.20f);
    }

    /// <summary>World-space spawn point at the bottom center of the portal.</summary>
    public Vector3 SpawnPoint => GlobalPosition + Vector3.Up * 1.1f;
}
