using System.Collections.Generic;
using Godot;
using Terraria3D.audio;
using Terraria3D.entities;
using Terraria3D.items;

namespace Terraria3D.world;

/// <summary>
/// Terraria Wiring &amp; Mechanisms engine: connects Switch / DartTrap / Teleporter / Lamp / Door
/// nodes via 3D voxel wire paths and propagates instant BFS circuit pulses.
/// </summary>
public partial class WiringSystem : Node3D
{
    public sealed class WiredDevice
    {
        public Vector3I VoxelPos;
        public string DeviceType = "";
        public Node3D? Visual;
        private bool _state;
        public bool State
        {
            get => _state;
            set
            {
                _state = value;
                if (DeviceType == "Switch" && Visual is MeshInstance3D mesh &&
                    mesh.MaterialOverride is StandardMaterial3D material)
                {
                    material.Emission = material.AlbedoColor;
                    material.EmissionEnabled = value;
                }
            }
        }
    }

    private readonly HashSet<Vector3I> _wires = new();
    private readonly Dictionary<Vector3I, WiredDevice> _devices = new();
    private readonly List<MeshInstance3D> _wireVisuals = new();

    public Main? MainScene { get; set; }
    private readonly StatueMechanisms _statues = new();
    public override void _PhysicsProcess(double delta) => _statues.Advance(delta);
    public int TriggeredCount { get; private set; }
    public int WireCount => _wires.Count;
    public IEnumerable<Vector3I> WirePositions => _wires;
    public IEnumerable<WiredDevice> Devices => _devices.Values;
    public int DeviceCount => _devices.Count;

    public bool HasDeviceAt(Vector3I pos, string deviceType) =>
        _devices.TryGetValue(pos, out var dev) && dev.DeviceType == deviceType;

    public bool GetDeviceStateAt(Vector3I pos) =>
        _devices.TryGetValue(pos, out var dev) && dev.State;

    public void RestoreWire(Vector3I pos) => PlaceWire(pos);

    public WiredDevice RestoreDevice(Vector3I pos, string deviceType, bool state)
    {
        var dev = PlaceDevice(pos, deviceType);
        dev.State = state;
        return dev;
    }

    public bool PlaceWire(Vector3I pos)
    {
        if (!_wires.Add(pos)) return false;
        if (MainScene?.Terrain != null)
        {
            var m = new MeshInstance3D
            {
                Position = MainScene.Terrain.ToGlobal((Vector3)pos + Vector3.One * 0.5f),
                Mesh = new BoxMesh { Size = Vector3.One * 0.14f },
                MaterialOverride = new StandardMaterial3D
                {
                    AlbedoColor = new Color(1f, 0.14f, 0.14f, 0.8f),
                    EmissionEnabled = true,
                    Emission = new Color(1f, 0.12f, 0.12f),
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                },
            };
            AddChild(m);
            _wireVisuals.Add(m);
        }
        return true;
    }

    public WiredDevice PlaceDevice(Vector3I pos, string deviceType)
    {
        _wires.Add(pos);
        Node3D? visual = null;
        if (MainScene?.Terrain != null)
        {
            Color col = deviceType switch
            {
                "Teleporter" => new Color(0.88f, 0.72f, 0.18f),
                "DartTrap" => new Color(0.45f, 0.48f, 0.52f),
                "Lamp" => new Color(1f, 0.88f, 0.45f),
                _ => new Color(0.75f, 0.28f, 0.28f),
            };
            var box = new MeshInstance3D
            {
                Name = $"{deviceType}_{pos.X}_{pos.Y}_{pos.Z}",
                Position = MainScene.Terrain.ToGlobal((Vector3)pos + new Vector3(0.5f, 0.25f, 0.5f)),
                Mesh = new BoxMesh { Size = deviceType == "Teleporter" ? new Vector3(1.1f, 0.18f, 1.1f) : new Vector3(0.42f, 0.42f, 0.42f) },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = col, Roughness = 0.4f },
            };
            AddChild(box);
            visual = box;
        }
        var dev = new WiredDevice { VoxelPos = pos, DeviceType = deviceType, Visual = visual };
        _devices[pos] = dev;
        return dev;
    }

    public bool AddDevice(Vector3I pos, string deviceType) => PlaceDevice(pos, deviceType) != null;

    /// <summary>Fire an electrical pulse from <paramref name="origin"/> along all connected wire cells.</summary>
    public int TriggerAt(Vector3I origin)
    {
        if (!_wires.Contains(origin)) return 0;
        SoundManager.Play("Menu_Tick", -3f);

        if (_devices.TryGetValue(origin, out var source) && source.DeviceType == "Switch")
            source.State = !source.State;
        return Pulse([origin]);
    }

    // Vanilla TripWire covers the whole 3x3 lock. Start all branches in one
    // traversal so a loop that crosses two corners only fires a device once.
    internal void TriggerGemLock(Vector3I center, Vector3I normal)
    {
        SoundManager.Play("Mech_0", pitchJitter: 0.1f);
        var across = new Vector3I(normal.Z, 0, -normal.X);
        var sources = new HashSet<Vector3I>();
        for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            {
                var cell = center + across * x + Vector3I.Up * y;
                if (_wires.Contains(cell)) sources.Add(cell);
            }
        if (sources.Count > 0) Pulse(sources);
    }

    private int Pulse(HashSet<Vector3I> sources)
    {
        var visited = new HashSet<Vector3I>(sources);
        var queue = new Queue<Vector3I>(sources);
        var reachedTeleporters = new List<WiredDevice>();
        int activated = 0;

        Vector3I[] dirs = [Vector3I.Left, Vector3I.Right, Vector3I.Up, Vector3I.Down, Vector3I.Forward, Vector3I.Back];
        while (queue.Count > 0 && visited.Count < 256)
        {
            var cur = queue.Dequeue();
            if (!sources.Contains(cur) && _devices.TryGetValue(cur, out var dev))
            {
                activated++;
                dev.State = !dev.State;
                if (dev.DeviceType == "Teleporter")
                {
                    reachedTeleporters.Add(dev);
                }
                else if (dev.DeviceType == "DartTrap" && MainScene != null && dev.Visual != null)
                {
                    var dart = new MagicProjectile
                    {
                        Position = dev.Visual.GlobalPosition + Vector3.Forward * 0.6f,
                        Velocity = Vector3.Forward * 22f,
                        Damage = 25,
                        PierceRemaining = 1,
                        BoltColor = new Color(0.45f, 0.92f, 0.25f),
                        Kind = DamageType.Ranged,
                    };
                    MainScene.AddChild(dart);
                }
            }

            foreach (var d in dirs)
            {
                var next = cur + d;
                if (_wires.Contains(next) && visited.Add(next))
                    queue.Enqueue(next);
            }
        }

        // One toggle per furniture object even if the same circuit crosses several tiles.
        if (MainScene != null)
            foreach (var node in GetTree().GetNodesInGroup("switchable_furniture"))
                if (node is PlacedHouseItem fixture && !fixture.IsQueuedForDeletion() &&
                    fixture.GetParent() == MainScene && fixture.TouchesWire(visited))
                {
                    fixture.ToggleFixture();
                    activated++;
                }

        if (MainScene != null && MainScene.Network?.IsClient != true)
            foreach (var node in GetTree().GetNodesInGroup("wired_statues"))
                if (node is PlacedHouseItem statue && statue.GetParent() == MainScene &&
                    !statue.IsQueuedForDeletion() && statue.TouchesWire(visited) && _statues.Trigger(MainScene, statue))
                    activated++;

        // Teleporter link: teleport player to the other reached Teleporter pad!
        if (reachedTeleporters.Count >= 1 && MainScene?.Player != null)
        {
            var dest = reachedTeleporters[^1];
            if (dest.Visual != null)
            {
                MainScene.Player.GlobalPosition = dest.Visual.GlobalPosition + Vector3.Up * 1.1f;
                SoundManager.Play("Item_6", -3f);
            }
        }

        TriggeredCount += activated;
        return activated;
    }
}
