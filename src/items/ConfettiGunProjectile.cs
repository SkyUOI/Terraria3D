using System.Collections.Generic;
using Godot;
using Terraria3D.entities;

namespace Terraria3D.items;

/// <summary>
/// Vanilla 1.4.6.2 Confetti Gun projectile 178: invisible marker with timeLeft=2 updates;
/// death spawns 85 Dust 139-142 confetti particles and 40 Gore 276-282 strips inheriting velocity.
/// </summary>
public partial class ConfettiGunProjectile : Node3D
{
    private sealed class Strip
    {
        public MeshInstance3D Node = null!;
        public Vector3 Velocity;
        public Vector3 Axis;
        public float Spin;
        public float Life;
        public float Age;
        public float BaseScale;
    }

    public Player? OwnerPlayer { get; set; }
    public string SourceItemId { get; set; } = "ConfettiGun";
    public int ProjectileId => SandgunCatalog.ConfettiProjectileId;
    public int Damage => 0;
    public Vector3 Velocity { get; set; }
    public int RemainingUpdates { get; set; } = SandgunCatalog.ConfettiTimeLeftUpdates;
    public int TimeLeftUpdates => SandgunCatalog.ConfettiTimeLeftUpdates;
    public int ExtraUpdates => 0;
    public string SpriteName => "Projectile_178";
    public int SpriteFrames => 1;
    public bool HasBurst { get; private set; }
    public bool Finished => _finished;
    public int BurstDustCount { get; private set; }
    public int BurstGoreCount { get; private set; }
    public Vector3 BurstPosition { get; private set; }
    public int AgeUpdates { get; private set; }
    public float AgeSeconds { get; private set; }

    private readonly List<Strip> _strips = new();
    private float _effectTimer;
    private bool _finished;

    public override void _Ready()
    {
        AddToGroup("ranged_projectile");
        AddToGroup("confetti_gun_projectile");
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        if (_finished)
        {
            TickBurstEffect(dt);
            return;
        }
        if (OwnerPlayer == null || !GodotObject.IsInstanceValid(OwnerPlayer))
        {
            QueueFree();
            return;
        }
        AgeSeconds += dt;
        AgeUpdates++;
        RemainingUpdates--;
        if (RemainingUpdates <= 0)
        {
            Burst(GlobalPosition);
            return;
        }
        StepMove(dt);
    }

    private void StepMove(float dt)
    {
        Vector3 prev = GlobalPosition;
        Vector3 step = Velocity * dt;
        Vector3 next = prev + step;
        float stepLen = step.Length();
        if (stepLen > 0.0001f && OwnerPlayer?.MainScene?.Terrain != null)
        {
            using var tool = OwnerPlayer.MainScene.Terrain.GetVoxelTool();
            if (tool != null)
            {
                Vector3 dir = step / stepLen;
                var hit = tool.Raycast(prev, dir, stepLen + 0.05f);
                if (hit != null)
                {
                    GlobalPosition = prev + dir * Mathf.Max(0f, hit.Distance);
                    Burst(GlobalPosition);
                    return;
                }
            }
        }
        GlobalPosition = next;
    }

    private void Burst(Vector3 position)
    {
        if (HasBurst) return;
        HasBurst = true;
        _finished = true;
        GlobalPosition = position;
        BurstPosition = position;
        BurstDustCount = SandgunCatalog.ConfettiBurstDustCount;
        BurstGoreCount = SandgunCatalog.ConfettiBurstGoreCount;
        SpawnConfettiDust(position);
        SpawnConfettiStrips(position);
        _effectTimer = 1.15f;
    }

    private void SpawnConfettiDust(Vector3 position)
    {
        Node parent = GetTree()?.CurrentScene ?? GetParent();
        if (parent == null) return;
        // Vanilla: 85 Dust with random IDs 139..142, scale 1.2.
        int total = SandgunCatalog.ConfettiBurstDustCount;
        int colors = SandgunCatalog.ConfettiDustLast - SandgunCatalog.ConfettiDustFirst + 1;
        int assigned = 0;
        for (int i = 0; i < colors; i++)
        {
            int count = i == colors - 1 ? total - assigned : total / colors;
            assigned += count;
            VanillaDustBurst.Spawn(parent, position,
                SandgunCatalog.ConfettiDustFirst + i, count, 3.4f, 0.85f, 0.8f, 1.05f,
                "confetti_dust");
        }
    }

    private void SpawnConfettiStrips(Vector3 position)
    {
        Node parent = GetTree()?.CurrentScene ?? GetParent();
        if (parent == null) return;
        Color[] colors =
        {
            new(1f, 0.35f, 0.75f), new(1f, 0.85f, 0.25f), new(0.45f, 0.95f, 0.4f),
            new(0.35f, 0.65f, 1f), new(1f, 0.55f, 0.25f), new(0.75f, 0.45f, 1f),
            new(0.95f, 0.95f, 0.95f),
        };
        var quad = new QuadMesh { Size = new Vector2(0.13f, 0.045f) };
        Vector3 baseDir = Velocity.LengthSquared() > 0.001f ? Velocity.Normalized() : Vector3.Forward;
        for (int i = 0; i < SandgunCatalog.ConfettiBurstGoreCount; i++)
        {
            var material = new StandardMaterial3D
            {
                AlbedoColor = colors[i % colors.Length],
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                EmissionEnabled = true,
                Emission = colors[i % colors.Length] * 0.25f,
            };
            var node = new MeshInstance3D
            {
                Name = $"ConfettiStrip_{i}",
                Mesh = quad,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3((GD.Randf() - 0.5f) * 0.25f,
                    (GD.Randf() - 0.5f) * 0.25f, (GD.Randf() - 0.5f) * 0.25f),
            };
            AddChild(node);
            Vector3 rnd = new(GD.Randf() * 2f - 1f, GD.Randf() * 2f - 1f, GD.Randf() * 2f - 1f);
            Vector3 vel = Velocity + baseDir * (float)GD.RandRange(0.5, 3.5) + rnd * 2.2f;
            var axis = new Vector3(GD.Randf() * 2f - 1f, GD.Randf() * 2f - 1f, GD.Randf() * 2f - 1f);
            if (axis.LengthSquared() < 0.001f) axis = Vector3.Right;
            _strips.Add(new Strip
            {
                Node = node,
                Velocity = vel,
                Axis = axis.Normalized(),
                Spin = (float)GD.RandRange(-9.0, 9.0),
                Life = (float)GD.RandRange(0.65, 1.15),
                BaseScale = (float)GD.RandRange(0.8, 1.25),
            });
        }
    }

    private void TickBurstEffect(float dt)
    {
        _effectTimer -= dt;
        for (int i = _strips.Count - 1; i >= 0; i--)
        {
            var strip = _strips[i];
            strip.Age += dt;
            if (strip.Age >= strip.Life)
            {
                if (GodotObject.IsInstanceValid(strip.Node)) strip.Node.QueueFree();
                _strips.RemoveAt(i);
                continue;
            }
            strip.Velocity += Vector3.Down * 4.5f * dt;
            strip.Velocity *= 1f - Mathf.Min(0.9f, 1.8f * dt);
            strip.Node.Position += strip.Velocity * dt;
            strip.Node.Rotate(strip.Axis, strip.Spin * dt);
            float t = strip.Age / strip.Life;
            strip.Node.Scale = Vector3.One * (strip.BaseScale * (1f - t * 0.25f));
        }
        if (_effectTimer <= 0f)
        {
            foreach (var strip in _strips)
                if (GodotObject.IsInstanceValid(strip.Node)) strip.Node.QueueFree();
            _strips.Clear();
            QueueFree();
        }
    }
}
